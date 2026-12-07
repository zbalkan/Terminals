# Terminals.External consumer and compatibility audit

This document records the source-level dependency contracts of `Terminals.External` for the 5.0.0 modernization. It is an evidence record, **not a second roadmap or status tracker**. The consolidated work matrix remains in [Dependency-modernization-roadmap.md](Dependency-modernization-roadmap.md).

**Historical baseline:** `master` `dd9871feea5bf51afaadd5f66f0f487b811c654d` (November 11, 2026). The inspection covered `Terminals.External.csproj`, its compiled source, and first-party C# reference checks, including generated WinForms designer files. No build or runtime validation was performed for this audit.

## Confirmed first-party consumers

| Component | Source-level consumer or contract | Conclusion |
|---|---|---|
| Command-line parser (`CommandLineArguments.cs`) | `Source/Terminals/Program.cs` uses `Parser.ParseArguments` for startup options; `CommandLineArgs` is forwarded through the named-pipe command service | Retain parser and its argument attributes; a parser replacement would need CLI compatibility tests |
| `IconHandler.cs` | `Forms/OrganizeShortcuts.cs:127`, `Wizard/MMC/MMCFile.cs:71` and `Wizard/SpecialCommandsWizard.cs:86,111,154` extract icons from executable files | Retain icon extraction; it supports shortcut and wizard UI |
| `MagicPaket.cs` / `MagicPacket` | `Network/Tools/WakeOnLan.cs:18` | Retain magic-packet format; offloading the UDP send is a separate responsiveness task |
| `Unified.Network.SNTP.NTPClient` | `Network/Tools/NTP/NetworkTime.cs:17–45` | Retain until the separate asynchronous NTP migration |
| `WhoisResolver` | `Network/Tools/WhoIs/WhoIs.cs:21,30` | Retain until the separate bounded asynchronous WHOIS migration |
| `Unified.Serialize` — XML methods | `Data/Credentials/StoredCredentials.cs:99,195`, `Data/DB/FavoriteDetails.cs:121,173`, `Data/History/ConnectionHistory.cs:144,165` and `Settings/ToolStripSettings.cs:34` | Retain current XML method behavior and persisted data formats |
| `Unified.Serialize` — binary methods | Legacy `Network/Services/Server.cs:90` and `Client.cs:92` | Retired in 5.0.0 alongside the network scanner's Direct Connection tab |
| `Unified.StreamHelper` | The XML serializer passed only `MemoryStream` | Retired after replacing its conversion calls with `MemoryStream.ToArray()` and `Encoding.UTF8.GetString()` |
| Encryption helpers | `Source/Terminals/Security/PasswordFunctions.cs` imports `Unified.Encryption` and `Unified.Encryption.Hash` | Preserve existing password formats and DPAPI compatibility until an explicitly tested migration |
| Office 2007 rendering | Rendering files remain compiled by `Terminals.External.csproj` and the theming functionality is retained | Do not fold UI theming changes into dependency cleanup |

References above refer to files at the stated baseline. A source reference establishes a compile-time or code-level consumer, not full runtime acceptance.

## Legacy TCP favorites sharing and BinaryFormatter

`Network/Services/Server.cs` and `Client.cs` are compiled by the Terminals application, and they retain a `BinaryFormatter` wire format through `Unified.Serialize`. `Server.Start` would bind a TCP listener to `IPAddress.Any` on port **1216**. The server receives a username buffer and then sends serialized favorites without a visible authentication or authorization check. The client deserializes a TCP response using `BinaryFormatter.Deserialize`.

This is a concrete **unsafe deserialization path if invoked with attacker-controlled input**, consistent with Microsoft's [BinaryFormatter security guidance](https://learn.microsoft.com/en-us/dotnet/standard/serialization/binaryformatter-security-guide). The Network Scanner's **Direct Connection** tab contained the entry points for starting the TCP listener and connecting a client. The first retirement commit missed those active callers and failed compilation; a follow-up removed the tab and handlers while retaining the port scanner. The sender and receiver also depend on a historical binary wire contract, so simply deleting `SerializeBinary` and `DeSerializeBinary` would break these compiled callers.

The client currently reads a single buffer of at most 4096 bytes before attempting deserialization; it does not implement complete message framing. If this feature is supported, that is an independent correctness issue as well as the unsafe deserialization issue. The retired TCP protocol has no replacement. Users retain normal local favorites import/export capabilities. The WCF named-pipe single-instance command service is separate and unchanged.

## StreamHelper read semantics

`StreamToBytes` allocates using `Stream.Length` and calls `Stream.Read` once without checking the returned count. This would be incorrect for an arbitrary stream that permits short reads. The currently identified serializer call sites use `MemoryStream`, so no user-visible truncation has been established from that helper. After retirement, `SerializeXMLAsBytes` uses `MemoryStream.ToArray()`, and `SerializeXMLAsString` uses `Encoding.UTF8.GetString()` over that array. No general-purpose stream-reading contract is introduced.

## Cleanup constraints

`Terminals.External` is a separately compiled assembly exposing some public utility classes. Absence of an in-repository method call is not sufficient evidence that external plugins or older integrations never reference it. The legacy favorites sharing files and the now-unneeded `StreamHelper.cs` were removed in narrow changes. This remains a historical source audit; removal of other public API requires a separate compatibility assessment.

The immediate runtime work remains in the permanent roadmap: WMI/Services responsiveness, NTP and WHOIS asynchronous operations, and release compatibility checks. This document does not change their status. The single roadmap and status tracker remains PR #6. The two code changes were merged separately to `master`.

## Candidate consumer reconciliation (29 November 2026)

The `37e161e` utility candidate and qualification-only `eccfc2e` source inventory supersede the historical active-consumer statements above. [CI #46286733731](https://github.com/zbalkan/Terminals/actions/runs/46286733731) ran git grep over the tracked C# files. No active first-party references to the retired NTPClient, WhoisResolver, MagicPacket, IconHandler or generic parser remain; the only matches in the retired-type search were the Wake-on-LAN format comment and new CommandLineParser calls. WhoisQuery now lives under the application network tools. Its UI and tests retain the same asynchronous implementation. Unified.Serialize remains in Terminals.External: credentials, SQL favorite properties, history, toolbar settings and serialization tests still consume it. Office 2007 rendering and historical encryption helpers remain unchanged by explicit decision.

The documented [plugin extension contract](WriteNewPlugin.md) uses Terminals.Common.dll and IConnectionPlugin. The five shipped plugin projects reference Terminals.Common, not Terminals.External. The application and Tests retain direct Terminals.External references. No exhaustive external-consumer inventory is possible from this repository; removal of previously public utility types and relocation of WhoisQuery are compatibility changes that must be disclosed. Do not represent them as binary-compatible for arbitrary out-of-tree callers.

### TabControl feasibility

The retained TabControl project is a custom BaseStyledPanel/Panel control, not a native TabPage collection. MainForm and its designer own tab mouse/selection, overflow menu, full-screen and tooltip event wiring. TerminalTabsSelectionControler owns detached-window movement and connection selection; TabControlRemover owns confirmation and connection disposal; TabControlFilter handles favorite and capture-manager lookups. TabControlItem contains title, visibility, close state and preview geometry. These application contracts, not just the visual style, define replacement requirements.

| Alternative | Findings |
|---|---|
| [Native WinForms TabControl](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.tabcontrol?view=netframework-4.8.1) | Available in retained framework; TabPages, SelectedTab, GetTabRect and owner drawing provide foundations. Close commands, detach/reattach, header hiding and preview/overflow require adaptation. Prefer a minimal existing-controller integration. |
| [WinTabControls 1.6.0](https://www.nuget.org/packages/WinTabControls) | References same TabStrips article; package alone does not establish maintenance, matching APIs or original licensing. Not selected. |
| [DockPanelSuite 3.1.1](https://www.nuget.org/packages/DockPanelSuite/3.1.1) | MIT and .NET Framework-compatible, but full docking framework is broader than the current application requires. Not selected. |

Qualification-only prototype `aa39645ab7012c92f29d90bb4552a2eeb0f8e21e` ([CI #46286862804](https://github.com/zbalkan/Terminals/actions/runs/46286862804)) adds two tests using native WinForms TabControl/TabPage and a Panel, without production changes. General CI confirmed both passed: selection and hosting, and reparenting the same panel to a Form and back without disposal or loss of its Tag. This establishes a limited feasibility result, not actual interactive control/ActiveX handle preservation or RDP acceptance. A production replacement must separately qualify selection event ordering, confirmation, exactly-once disposal, detached window and shutdown lifecycle, header hiding, menus/overflow, previews, DPI and real RDP/ActiveX hosting. Do not introduce an additional docking dependency or change the existing Office 2007 themes without approval.

### Production replacement reconciliation

DR-10 candidate `ec277025e95ec8736214f8d17019ee1f1a81d367` uses native ToolStrip buttons and a Panel content host rather than the prototype native TabControl. Existing application controllers retain ownership of connection lifecycle, and a tab panel transfers between hosts without deliberate connection recreation. Legacy embedded project removed; no additional package. [Exact-SHA CI #46530543578](https://github.com/zbalkan/Terminals/actions/runs/46530543578) passed, including ten additional lifecycle/host regressions. Generic control identity and automated disposal evidence do not establish live RDP ActiveX continuity or actual interactive pointer, menu, full-screen and DPI behaviour. See the roadmap and release acceptance procedure for outstanding acceptance.


## Integrated implementation reconciliation (1 December 2026)

The utility chain, native ToolStrip/Panel host (`ec27702`) and approved shared Silver/Blue/Black Office 2007 renderer (`4122845`) are integrated into master. Earlier candidate-only and unchanged-renderer statements are historical. Terminals.External remains for supported retained functionality and compatibility; legacy cryptographic migration is deferred. Generic control identity tests do not establish live ActiveX continuity. See the sole roadmap for current acceptance status.


## Cleanup candidate reconciliation

The approved cleanup candidate removes the obsolete deployment manifest, duplicate uncompiled DesktopSizeCalculator, unused capture helpers and unused duplicate application image resources. Plugin-owned protocol icons and active MMC shortcuts remain; History source artwork is deliberately retained. Exact cleanup HEAD `40bd6be0fee7eed372f72b7440dfefa4271bbd4e` passed [CI #46701226124](https://github.com/zbalkan/Terminals/actions/runs/46701226124) with 511 tests passed and one historical skip. The qualified commit is integrated into master by non-forced fast-forward with explicit user approval. Post-integration master CI #46715043579 passed.


### Final development baseline (1 December 2026)

Master `34f1b4552823200018ba81da48b12223b3680f9e` includes CP-01–03 after CU-01–08. [CI #46739626695](https://github.com/zbalkan/Terminals/actions/runs/46739626695) passed all four jobs, with 517 tests passed, zero failed and one historical DPAPI skip. This is automated development qualification, not independent artifact inspection, licence clearance or interactive acceptance. See the active roadmap for remaining gates.


### T03 integrated baseline

Master `5c8b4444404b8efb0ce9200e025099e591144339`; [candidate CI #46746779548](https://github.com/zbalkan/Terminals/actions/runs/46746779548) passed all four jobs (524 passed, zero failed, one historical DPAPI skip). [Post-integration CI #46747790610](https://github.com/zbalkan/Terminals/actions/runs/46747790610) passed all four jobs (524 passed, zero failed, one historical DPAPI skip). Interactive acceptance and independent distribution/licence assessment remain outstanding.
