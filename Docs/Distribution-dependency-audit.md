# Distribution dependency audit

**Evidence baseline:** master `dbd7398176f2c855f2f307a48af8db4e9059e756`, 29 November 2026. This is a point-in-time evidence record, not a second roadmap or a legal compliance attestation. The sole work tracker is [Dependency-modernization-roadmap.md](Dependency-modernization-roadmap.md).

## Verified build and payload

Inspected all solution project files, the remaining packages.config, PackageFiles.ps1, payload assertions, packaging and installer scripts, COM generation, and exact-SHA [master CI #46223868083](https://github.com/zbalkan/Terminals/actions/runs/46223868083), including [packaging job](https://github.com/zbalkan/Terminals/actions/runs/46223868083/job/141224409182). The shared manifest contains 68 entries, 42 DLL paths and one application EXE. CI verified 1,200 tracked paths against the binary/build-output guard, 68 manifest entries, 204 staged/ZIP content hashes across repeated packaging, SHA-256 payload integrity, and silent installation/uninstallation. The installed and portable modes differ intentionally. This is logical payload reproducibility within a build, not independent byte-identical rebuilds.

No tracked EXE, DLL, OCX, MSI, PDB or NUPKG was found by the guard. The payload includes neither mstscax.dll nor Npcap, nor independent PuTTY, VNC, Citrix or OpenSSH clients. The two managed MSTSC wrappers appear both at the root and in the RDP plugin directory. Retain them until consumer/loader evidence supports removal.

## Managed runtime package license metadata

The following table maps direct runtime references and the observed CodePages transitive asset to the existing distribution manifest. Versions are from the pinned project references or the exact-SHA CI build log. The linked package metadata identifies license families, not a complete redistribution clearance. The actual restored assets and license/NOTICE files must be examined before public release.

| Package (exact version) | Declared license | Payload |
|---|---|---|
| [EntityFramework 6.5.2](https://www.nuget.org/packages/EntityFramework/6.5.2) | MIT | EntityFramework.dll; EntityFramework.SqlServer.dll |
| [FluentValidation 11.12.0](https://www.nuget.org/packages/FluentValidation/11.12.0) | Apache-2.0 | FluentValidation.dll |
| [Newtonsoft.Json 13.0.4](https://www.nuget.org/packages/Newtonsoft.Json/13.0.4) | MIT | Newtonsoft.Json.dll |
| [SharpZipLib 1.4.2](https://www.nuget.org/packages/SharpZipLib/1.4.2) | MIT | ICSharpCode.SharpZipLib.dll |
| [DnsClient 1.8.0](https://www.nuget.org/packages/DnsClient/1.8.0) | Apache-2.0 | DnsClient.dll |
| [SharpPcap 6.3.1](https://www.nuget.org/packages/SharpPcap/6.3.1) | MIT | SharpPcap.dll |
| [PacketDotNet 1.4.8](https://www.nuget.org/packages/PacketDotNet/1.4.8) | MPL-2.0 | PacketDotNet.dll |
| [Be.Windows.Forms.HexBox.Net8 2.1.0](https://www.nuget.org/packages/Be.Windows.Forms.HexBox.Net8/2.1.0) | MIT | Be.Windows.Forms.HexBox.dll |
| [ZedGraph 5.2.1](https://www.nuget.org/packages/ZedGraph/5.2.1) | LGPL (upstream LGPL-2.1; confirm exact version terms) | ZedGraph.dll; 13 resource satellites |
| [log4net 3.5.0](https://www.nuget.org/packages/log4net/3.5.0) | Apache-2.0 | log4net.dll |
| [System.Buffers 4.6.1](https://www.nuget.org/packages/System.Buffers/4.6.1) | MIT | System.Buffers.dll |
| [System.Memory 4.6.3](https://www.nuget.org/packages/System.Memory/4.6.3) | MIT | System.Memory.dll |
| [System.Numerics.Vectors 4.6.1](https://www.nuget.org/packages/System.Numerics.Vectors/4.6.1) | MIT | System.Numerics.Vectors.dll |
| [System.Runtime.CompilerServices.Unsafe 6.1.2](https://www.nuget.org/packages/System.Runtime.CompilerServices.Unsafe/6.1.2) | MIT | System.Runtime.CompilerServices.Unsafe.dll |
| [System.Threading.Tasks.Extensions 4.6.3](https://www.nuget.org/packages/System.Threading.Tasks.Extensions/4.6.3) | MIT | System.Threading.Tasks.Extensions.dll |
| [System.Text.Encoding.CodePages 9.0.5](https://www.nuget.org/packages/System.Text.Encoding.CodePages/9.0.5) | MIT | System.Text.Encoding.CodePages.dll (transitive; copied according to CI log) |

Log4net remains in packages.config in Terminals.Common; the other 14 direct runtime references are PackageReference in Terminals.csproj. CodePages is a transitive SharpPcap dependency. The historical VSTest deployment mismatch (requested assembly 9.0.0.0, restored 9.0.0.5) was observed in both partitions of [CI #46226874519](https://github.com/zbalkan/Terminals/actions/runs/46226874519). The test-only redirect in `a1b0078` and current pinned Microsoft.TestPlatform 18.10.1 are retained. Neither partition reported the mismatch in [CI #46228444496](https://github.com/zbalkan/Terminals/actions/runs/46228444496) or exact integrated master [CI #47173581390](https://github.com/zbalkan/Terminals/actions/runs/47173581390). The latter explicitly ran VSTest 18.10.1 in both partitions; 471 general and 64 database tests passed, with one historical DPAPI skip. Its application and test output CodePages assemblies both have identity 9.0.0.5 and SHA-256 `20f24fa3354beebf3fee251b745fa58a0e399caf5a461c641b2941fdd7286aa9`. This establishes non-reproduction under the qualified CI configuration, not isolated causality of either mitigation or live production packet-capture acceptance. No package version change or production binding redirect is justified by this evidence. Test-only packages (MSTest, Castle.Core, Moq, FlaUI and reference assemblies) are not in the shared manifest. Keep the restored project.assets.json files and packages.config as the dependency evidence rather than creating a separately maintained transitive inventory.

## License and prerequisite findings

- The baseline payload lacks the repository LICENSE.md and third-party notices. The repository's existing MS-CL license requires applicable source and license availability. Candidate `4c1a7f6` copies LICENSE.md and updated System-Requirements.md into both packages using the existing linked-content and manifest mechanisms. It also corrects the app.config runtime SKU from 4.8 to 4.8.1. No license text was changed.
- MIT and Apache-2.0 packages require applicable copyright, license and NOTICE preservation. Check the original package contents and upstream version-specific notices; a package gallery link alone is insufficient.
- PacketDotNet MPL-2.0 requires applicable covered-source availability and notice obligations. ZedGraph's package links to the GNU LGPL and the [upstream repository](https://github.com/ZedGraph/ZedGraph) includes LGPL-2.1 text. Verify exact released sources, redistribution conditions and replaceability of the dynamically linked library before distribution. Do not infer the precise license version from the current upstream branch alone.
- In-tree TabControl, Terminals.External and historical source/assets require attribution review independent of NuGet. The existing project license does not establish the provenance of every incorporated file.
- The x86 application targets .NET Framework 4.8.1; [Microsoft's compatibility matrix](https://learn.microsoft.com/en-us/dotnet/framework/install/versions-and-dependencies) defines runtime-compatible Windows versions. Actual interactive OS/architecture acceptance remains separate. Microsoft [documents generation of RDP ActiveX interop assemblies](https://learn.microsoft.com/en-us/windows/win32/termserv/calling-non-scriptable-interfaces); the project uses SDK tlbimp and aximp on the Windows control. Generation guidance is not a redistribution grant. Review the applicable SDK/Windows terms for the generated wrappers; do not redistribute mstscax.dll itself.
- [Npcap](https://npcap.com/) is an independently installed native packet capture prerequisite. Its free edition does not grant OEM redistribution rights; use separate installation under applicable terms. The x86 library/driver interoperability and capture permissions need native acceptance. External clients likewise have independent licenses.
- CI pins Inno Setup 7.1.1 installer and verifies its SHA-256 before running it. [Inno Setup licensing information](https://jrsoftware.org/inno-setup) requests commercial users purchase a license; confirm applicability to the release/build context. The legacy Chocolatey scripts still refer to the retired MSI format, are outside current CI distribution, and must not be published unchanged.

## Evidence limitations

The original baseline assessment above used source and CI logs. The later artefact inspection below directly inspected the validated distribution and restored-package evidence archives. Complete source-distribution arrangements, original embedded-source/asset licensing, COM redistribution permission, independent rebuild and Windows runtime qualification are not established. No public release was created.

## Notice candidate artefact inspection

Exact SHA: `4dcb5151a13b8cc16d089784f47cd1dca7174afd`, [CI #46228751394](https://github.com/zbalkan/Terminals/actions/runs/46228751394). Downloaded [distribution 15297655239](https://github.com/zbalkan/Terminals/actions/runs/46228751394/artifacts/15297655239) and [dependency evidence 15296692320](https://github.com/zbalkan/Terminals/actions/runs/46228751394/artifacts/15296692320). Independently recomputed both SHA-256 sums and all 42 DLL hashes in the portable ZIP against the evidence JSON: all matched. The notice file SHA-256 was `3eb06f2c98bc69abb4315a8f2ef92f95aded88c26963f1a7d962d77b89fd53b9`. The packaging job verified 71 shared payload entries and 213 idempotency hashes, and the installer smoke test compares every installed manifest file against the build. This is automated installation evidence, not an interactive runtime pass.

All four original package legal files (Newtonsoft.Json LICENSE.md, CodePages LICENSE.TXT and THIRD-PARTY-NOTICES.TXT, ZedGraph License-LGPL.txt) occur in the distributed notices after UTF-8 BOM/line-ending/outer whitespace normalisation. The 16 original nuspecs confirm versions and declared licences. Comparing repository revisions exposed an incorrect grouping of System.Threading.Tasks.Extensions 4.6.3; its actual commit is f62ca0009b038cab4725a720f386623a969d73ad, not 6b84308c9ad012f53240d72c1d716d7e42546483. Both commits have identical LICENSE blobs, so the text was correct but the attribution was not. Corrected in `1694dbf`. Candidate `92784fa` adds a completeness check against the restored metadata and original legal files; it is not a legal-clearance test.

### Classification of non-NuGet DLL paths

| Payload | Build provenance | Remaining licensing question |
|---|---|---|
| AxInterop.MSTSCLib.dll and MSTSCLib.dll (root and Plugins/Rdp) | Four paths; two byte-identical pairs in evidence; generated by Build/Generate-MstscInterop.ps1 from Windows mstscax.dll with SDK tlbimp/aximp | Applicable generated-output terms; native control excluded |
| TabControl.dll | Source/TabControl/TabControl.csproj, AssemblyName TabControl | Original TabStrips grant and attribution |
| Terminals.External.dll | Source/Terminals.External/Terminals.External.csproj | Embedded parser, IconHandler, MagicPaket, renderer, NTPClient and other provenance |
| Terminals.Common.dll | Source/Terminals.Common/Terminals.Common.csproj | Project and embedded-source terms |
| Plugins/Ica/Terminals.Plugins.Ica.dll | Source/Terminals.Plugins.Ica/Terminals.Plugins.Ica.csproj | Project and embedded-source terms |
| Plugins/Rdp/Terminals.Plugins.Rdp.dll | Source/Terminals.Plugins.Rdp/Terminals.Plugins.Rdp.csproj | Project and embedded-source terms |
| Plugins/Vnc/Terminals.Plugins.Vnc.dll | Source/Terminals.Plugins.Vnc/Terminals.Plugins.Vnc.csproj | Project and embedded-source terms |
| Plugins/Web/Terminals.Plugins.Web.dll | Source/Terminals.Plugins.Web/Terminals.Plugins.Web.csproj | Project and embedded-source terms |
| Plugins/Putty/Terminals.Plugins.Putty.dll | Source/Terminals.Plugins.Putty/Terminals.Plugins.Putty.csproj | Project and embedded-source terms |

Assembly names were checked in all eight project files; provenance classification does not establish original source rights.

### Source distribution requirements

| Component | Evidence and recommended release arrangement |
|---|---|
| Terminals MS-CL | LICENSE.md §3(A) requires recipients to receive applicable source code and a copy of the licence. Provide a source archive of the exact released commit (including applicable build inputs and licences) alongside binaries; confirm the terms for the packaged larger work. Do not assume a general repository URL alone meets the condition. |
| PacketDotNet MPL-2.0 | The actual package pins 690707ce56d6e9c266daf6236c4f76ac5035334c; the notice includes that revision and the MPL-2.0 text. Under §3.2 make covered source available under MPL and tell recipients how to obtain it by reasonable means. Verify source completeness and applicable build inputs. |
| ZedGraph LGPL-2.1 | Original NuGet legal file confirms LGPL-2.1; the v5.2.1 tag is 235c5adef2afac54b40b97dbc8f10cb5ace8b52d but the nuspec records no repository revision. Confirm that source corresponds to the packaged library and satellites; provide corresponding source under §4 and satisfy §6 for the combined work, including permitted modification/reverse engineering and a suitable replaceable shared library mechanism or another applicable option. Separate DLL layout is evidence, not proof of replaceability. |
| HexBox MIT | NuGet metadata names Bernhard Elbl and declares MIT, but records commit 545d2790cd8cfe3b832b6dcf6f67ebc38d1ecfcd without a repository URL. The package README points to the original SourceForge project and a separate editor consumer, not a confirmed source revision. Original project: https://github.com/bernharde/hexbox ; package: https://www.nuget.org/packages/Be.Windows.Forms.HexBox.Net8/2.1.0 . Exact fork attribution remains open. MIT itself does not impose a corresponding-source delivery obligation. |
| Generated COM wrappers | Microsoft documents generation and deployment (https://learn.microsoft.com/en-us/dotnet/framework/interop/deploying-an-interop-application), not an explicit redistribution grant for this control. Applicable SDK and Windows terms must be established. |

Historical CodeProject and CodeGuru references do not by themselves establish the licence applicable to the copied versions. The original NTP article is https://www.codeguru.com/csharp/c-sntp-client/ ; no specific redistribution grant was established. Retain the historical provenance findings and do not infer permission. Source archive arrangement, permission decisions and release approval remain open.


## Integrated notice qualification

[CI #46237552645](https://github.com/zbalkan/Terminals/actions/runs/46237552645), SHA `92784fa159d3599e64b7da00638dd800a0e01dd9`: 475 passed, 0 failed, 1 skipped. Independently downloaded distribution artifact [15299883876](https://github.com/zbalkan/Terminals/actions/runs/46237552645/artifacts/15299883876) and dependency evidence [15300453783](https://github.com/zbalkan/Terminals/actions/runs/46237552645/artifacts/15300453783). Checked both SHA256SUMS.txt entries, 71 portable entries, all 42 DLL SHA-256 values, 16 package labels/revision references and four original legal texts. All checked values matched. Notice SHA-256: `57a3dd757d68f31aeb45c9c678d7b92ca26dc24dddbc1a6ca6bad25f2b39ac64`. This check compares actual portable ZIP files and restored metadata; installer content equality was checked by CI, not interactive installation. These inspected `92784fa` artifacts did not include a project source ZIP. At this notice-qualification checkpoint, the separate candidate `4ff0c62` introduced exact-commit project source archiving, archive integrity and licence/notice verification, and a published source checksum; its source-archive qualification was not established by the `92784fa` inspection. Subsequent successful CI and independent source-archive verification are recorded under [Project source archive and binary revision evidence](#project-source-archive-and-binary-revision-evidence). That candidate did not bundle or verify corresponding third-party source.

### Additional provenance evidence

Valer Bocan publishes the successor to his original 2001 SNTP client under MIT at https://github.com/vbocan/sntp-client/tree/ad8512fa9a00e1e252c09332dfe9af11bfe9ff75 . The author's source history explicitly identifies the 2001 NTPClient and later SNTPClient rename. The 2019 version removes the Windows clock-setting functionality. This supports a possible maintained-license replacement but is not proof that all retained historical code or third-party modifications are covered by the later grant. Do not silently relicense the original file. Evaluate an equivalent replacement or obtain confirmation of the historical grant if required. HexEdit-Ribbon is a related mirror (https://github.com/harborsiem/HexEdit-Ribbon); the package-recorded HexBox commit did not resolve in that repository. No exact source match established. Microsoft SDK terms (https://github.com/microsoft/win32metadata/blob/main/licenses/sdk_license.txt) describe distributable code; applicability to these generated wrappers is not established by the generic SDK terms or generation guidance. The historic TabStrips, IconHandler, MagicPaket and Office renderer grants remain unverified. Preserve existing behaviour pending an explicit decision on permission or replacement.


## Project source archive and binary revision evidence

[CI #46240475615](https://github.com/zbalkan/Terminals/actions/runs/46240475615), SHA `4ff0c621501e0aa01e78ffbe514c7e2aaf15a18a`: downloaded [distribution 15301058320](https://github.com/zbalkan/Terminals/actions/runs/46240475615/artifacts/15301058320) and [dependency evidence 15301103164](https://github.com/zbalkan/Terminals/actions/runs/46240475615/artifacts/15301103164). All three published SHA-256 checksums and all 42 portable DLL hashes matched. The project source ZIP has 1,329 entries including directories, passes ZIP CRC checks and has the expected full commit SHA as its Git archive comment. The notice file matches the portable copy byte for byte. LICENSE.md differs only by CRLF vs LF (3,568 vs 3,503 bytes), and matches after normalisation. [Master CI #46244047226](https://github.com/zbalkan/Terminals/actions/runs/46244047226) passed after integration.

The distributed DLLs contain the following version-plus-revision strings, inspected directly in both the managed metadata and UTF-16 version-resource text in the preceding candidate and confirmed in the latest portable artifact:

| Package | Binary version string | Source evidence |
|---|---|---|
| PacketDotNet 1.4.8 | `1.4.8+690707ce56d6e9c266daf6236c4f76ac5035334c` | Agrees with nuspec, upstream Directory.Build.props and net472 project |
| ZedGraph 5.2.1 | `5.2.1+034c6a6212ad04e3beeadf4388cdd9f69cc82a81` | Same string in main DLL and all 13 satellites. The [binary-reported revision](https://github.com/ZedGraph/ZedGraph/commit/034c6a6212ad04e3beeadf4388cdd9f69cc82a81) is the immediate parent of [tag v5.2.1](https://github.com/ZedGraph/ZedGraph/tree/235c5adef2afac54b40b97dbc8f10cb5ace8b52d). The parent project still declares version 5.2.0; [comparison](https://github.com/ZedGraph/ZedGraph/compare/034c6a6212ad04e3beeadf4388cdd9f69cc82a81...235c5adef2afac54b40b97dbc8f10cb5ace8b52d) shows only version attributes, release history and nuspec packaging changes, no library algorithm changes. Consistent with a build before committing version updates; not proof of exact build inputs. Both revisions contain identical LGPL text (blob 84d86408f9d28f7a82240b1c1e90bd46c52b26aa). |
| HexBox 2.1.0 | `2.1.0+545d2790cd8cfe3b832b6dcf6f67ebc38d1ecfcd` | Agrees with nuspec; repository URL still absent |

Candidate `b66ad4d` adds a Windows product-version check for the 15 PacketDotNet and ZedGraph DLL paths, and publishes pinned PacketDotNet source and the ZedGraph tagged library source tree (source/, root license and README). Both repositories have no Git submodules at the selected revisions. The ZedGraph source subtree contains the net481 project, C# and resource files, nuspec, upstream strong-name key file and license; unrelated legacy vendored NuGet and MSBuild binaries are excluded. Git archive integrity, checkout SHAs, included licence bytes and project paths are checked; all five release-file hashes are published. Both ZedGraph revisions are documented in notices; LGPL modification/reverse-engineering terms are made explicit. This is a source-delivery implementation, not an assertion of independent reproducibility or LGPL runtime replaceability. CI and final archive inspection are required before integration. Verify corresponding-source completeness for distributed variants; record LGPL replaceability in controlled Windows testing. Other embedded source rights and generated COM wrapper terms remain open.


## Review decision: retain upstream strong-name keys

The actual CI distribution artifact 15303680913 from b66ad4d contained `PacketDotNet-source/packetnet.snk` and `ZedGraph-source/source/zedgraphkey.snk`. Both are publicly tracked 596-byte CAPI PRIVATEKEYBLOB (type 0x07), RSA2, 1024-bit strong-name key pairs. Neither is established to be a confidential credential or Authenticode signing key.

[Microsoft's strong-naming library guidance](https://learn.microsoft.com/dotnet/standard/library-guidance/strong-naming) recommends considering inclusion of the public/private strong-name key pair in source control. Strong names establish assembly identity, not publisher trust or a security boundary. Public keys and tokens must not be treated as proof of trustworthy code. No evidence establishes reuse of these key pairs for a security-sensitive purpose.

The proposed exclusion and extension-based archive guard were reversed in eba725f following review and user approval. Retain both upstream keys to support rebuilds with the original assembly identities. This is particularly relevant to ZedGraph library replacement under LGPL-2.1, but does not establish runtime replaceability by itself. The previous security-based deletion recommendation for artifact 15303680913 is withdrawn; that artifact remains historical evidence, not acceptance of the new candidate. Confidential release-signing credentials remain outside source archives. 

## Historical embedded-source evidence

Historical embedded provenance findings at eac633e:

| Component | Evidence | Required next check |
|---|---|---|
| CommandLineArguments.cs | Explicit Shared Source License for Command Line Parser Library; original header contains disclaimer and liability pass-through conditions | Retain complete header and notice text; verify distribution conforms |
| TabControl | Source references CodeProject article 13902; AssemblyInfo copyright 2006 | Locate original article/license and attribution |
| IconHandler | Gil Schmidt; CodeGuru article c4261 reference | Verify original license |
| MagicPaket | Copyright (c)2003 M. Kruppa | Locate original license or establish permission |
| Office 2007 Renderer | Phil Wright / ComponentFactory header | Verify original terms and notices |
| NTPClient | Copyright (C)2001 Valer BOCAN; CodeGuru c4207; disclaimer but no clear grant in inspected header | Locate original distribution grant |
| Other embedded code and assets | Not exhaustively audited | Review original file headers, historical sources and asset licenses |
| Generated MSTSC interop | SDK tlbimp/aximp over Windows mstscax.dll; native control not packaged | Verify applicable Windows SDK/Windows terms for generated output; generation documentation is not a license grant |

Do not infer a license grant from attribution alone. If provenance remains unresolved, decide explicitly whether to obtain permission, replace or retire the affected code. Do not silently relicense it.

## Dependency rationalisation candidate evidence (29 November 2026)

This update is an evidence record, not final legal clearance. Utility implementation candidate `37e161e9b8d8da65b2a080df5af2e7f8359f3ebc` passed 486 tests, zero failed, one historical skip ([CI #46252511142](https://github.com/zbalkan/Terminals/actions/runs/46252511142)). The separate [inventory CI #46286733731](https://github.com/zbalkan/Terminals/actions/runs/46286733731) adds only diagnostic workflow code; its source tree matches that candidate. The packaging job ran git grep across tracked C# files and printed the restored application project.assets.json graph for .NETFramework,Version=v4.8.1 and runtime identifiers. All four jobs passed. No CI artifacts were downloaded for this update.

| Package | Observed consumer or dependency edge | Decision |
|---|---|---|
| EntityFramework 6.5.2 | Existing EF6 file/SQL application architecture and SQL provider | Retain |
| FluentValidation 11.12.0 | CredentialSetValidator, DbBeforeConnectExecuteValidator, DbCredentialSetValidator, DbFavoriteValidator, DbNamedItemValidator, FavoriteValidator, NamedItemValidator, Validations | Retain |
| Newtonsoft.Json 13.0.4 | Updates/Release.cs and UpdateManager.cs, GitHub release JSON | Retain |
| SharpZipLib 1.4.2 | No C# consumer identified by grep for ICSharpCode/SharpZipLib, no restored incoming dependency edge | Remove; no replacement |
| DnsClient 1.8.0 | DNSLookup and DNS tests | Retain |
| SharpPcap 6.3.1 | PacketCapture and LibPcap | Retain |
| PacketDotNet 1.4.8 | SharpPcap requires 1.4.8; preserve explicit version pin | Retain |
| HexBox 2.1.0 | PacketCapture designer, DynamicByteProvider and provider tests; read-only offset/ASCII/scrolling UI | Retain |
| ZedGraph 5.2.1 | Ping and TraceRouteControl, both designers, plotted history, zoom, pan, hover and navigation | Retain |
| log4net 3.5.0 | Terminals.Common/Log.cs and logging configuration, separately restored packages.config | Retain |
| System.Buffers 4.6.1 | DnsClient requires 4.5.1; System.Memory requires 4.6.1 | Retain |
| System.Memory 4.6.3 | HexBox and SharpPcap require 4.6.3; CodePages requires 4.5.5 | Retain |
| System.Numerics.Vectors 4.6.1 | System.Memory requires 4.6.1 | Retain |
| System.Runtime.CompilerServices.Unsafe 6.1.2 | System.Memory and Tasks.Extensions require 6.1.2; PacketDotNet and CodePages require 6.0.0 | Retain |
| System.Threading.Tasks.Extensions 4.6.3 | FluentValidation requires 4.5.4 | Retain explicit version pin |
| System.Text.Encoding.CodePages 9.0.5 | SharpPcap requires 9.0.5 | Retain |

SharpZipLib itself depended on System.Memory 4.5.4 and Tasks.Extensions 4.5.2; neither support package becomes unnecessary when it is removed. The candidate `dfe17e39a579acb2f46d7d6da455f605ba2463c2` removes only the direct package reference, shared packaging manifest entry and corresponding package notice. No replacement library or package version churn. [Removal CI #46287030454](https://github.com/zbalkan/Terminals/actions/runs/46287030454) qualifies the resulting payload.

The distribution candidate `b2350216b3a524c51ebefffdf11f4222111e700f` combines the previously validated third-party source delivery changes with the utility chain and marks historical source notices as retired without deleting them. It adds attribution for the previously identified 23 identical Silk icon paths (21 distinct icons); Mark James's pinned [readme.txt](https://github.com/markjames/famfamfam-silk-icons/blob/ae40eb194a6e4e86ad64d677611868c3d22d3c2a/readme.txt) confirms CC BY 2.5 and the credit link. [Combined CI #46286787748](https://github.com/zbalkan/Terminals/actions/runs/46286787748) passed all four jobs (486 passed, zero failed, one skipped). Packaging logs confirm 16 matched package notices, four original packaged legal files, and revision strings for 15 PacketDotNet/ZedGraph DLL paths; publication generated the project and both third-party source archives and verified all five SHA-256 sums. The final [SharpZipLib removal CI #46287030454](https://github.com/zbalkan/Terminals/actions/runs/46287030454) passed all four jobs at `dfe17e3` (486 passed, zero failed, one skipped). Packaging logs confirmed 70 shared payload entries, notices for 15 packages and four original packaged legal files, and 15 binary revision strings. The revised manifest contains 41 DLL paths. No independent archive extraction was performed.

Final licensing remains deferred. The Office 2007 renderer provenance, legacy encryption/XML source and other embedded resources, LGPL replaceability, COM terms and HexBox attribution still require the applicable final assessment. The earlier historical findings remain evidence, not current inventory.

## DR-10 distribution reconciliation

Candidate `ec277025e95ec8736214f8d17019ee1f1a81d367`, [CI #46530543578](https://github.com/zbalkan/Terminals/actions/runs/46530543578), passed all four jobs (496 passed, zero failed, one historical DPAPI skip). The source tree no longer contains Source/TabControl; the solution, project references, historical application manifest and shared distribution list no longer reference TabControl.dll. The historical TabStrips attribution remains in the notices. The old TabControl entries above describe historical evidence, not the current distribution. Eight production projects and two test projects remain. The package check validated 69 shared payload entries with no unlisted non-exempt Release files, 40 DLL paths, 15 matched packages, four original legal files, 15 source revision strings and 207 idempotency hashes. Publication generated and verified all five file checksums. [Distribution artifact](https://github.com/zbalkan/Terminals/actions/runs/46530543578/artifacts/15430814848) and [dependency evidence](https://github.com/zbalkan/Terminals/actions/runs/46530543578/artifacts/15432386222) are available; independent extraction was not performed. Historical manifest entry for SharpZipLib and a direct test-project reference remain; SharpZipLib is not in the distributed application payload. Final licence disposition, remaining embedded-source and artwork provenance, corresponding-source inspection and LGPL replaceability remain separate acceptance requirements.


## Integrated baseline reconciliation (1 December 2026)

The nine modernisation commits including `b235021`, `dfe17e3`, `ec27702` and `4122845` are integrated. Historical master baseline `359168bde777054705ce86888170776840acd7ca` added RDP NLA correctness. Candidate CI #46691649682 and master CI #46694001686 passed all four jobs including notices, restored evidence, packaging and source delivery. Historical counts above are not final exact-SHA inventory. Residual SharpZipLib test/manifest references were subsequently assessed and removed on the cleanup candidate described below. Unified Office 2007 rendering supersedes previous renderer decisions; reassess retained helpers, artwork and attribution. Final independent archive extraction, LGPL replaceability and source/binary identity verification remain outstanding.


## Repository cleanup qualification (1 December 2026)

Master `f41abfc7b1d54e1bd2394986ebfffd1527d97f8a` passed [CI #46697204029](https://github.com/zbalkan/Terminals/actions/runs/46697204029) (505 passed, zero failed, one historical skip). Cleanup candidate `bde945df756159df09054c27fdbe59590b7e7586` retires the historical inactive manifest and residual test-only SharpZipLib. [Diagnostic audit #46699327622](https://github.com/zbalkan/Terminals/actions/runs/46699327622) packaging job reported SharpZipLib absent in five restored test targets and no tracked consumer of the retired DockerLab or standalone XML samples. Its file/general job exposed a capture file-lock regression subsequently corrected on the candidate. Final combined [CI #46700372818](https://github.com/zbalkan/Terminals/actions/runs/46700372818) passed all four jobs (510 passed, zero failed, one historical skip), including installer, ZIP and validated distribution publication. The cleanup branch subsequently incorporated non-overlapping master correction `0a5d119` in merge commit `40bd6be`; [CI #46701226124](https://github.com/zbalkan/Terminals/actions/runs/46701226124) passed all four jobs on exact HEAD `40bd6be0fee7eed372f72b7440dfefa4271bbd4e` (511 passed, zero failed, one historical DPAPI skip). Previous master `0a5d119` passed [CI #46700940863](https://github.com/zbalkan/Terminals/actions/runs/46700940863) (506 passed, zero failed, one historical skip). Interactive acceptance remains outstanding. Retain active plugin resources, History source artwork, MMC shortcut thumbnails, attribution, source provenance and LGPL obligations. Final independent distribution archive and licensing assessment remain outstanding.

Exact cleanup HEAD packaging logs record 1,144 tracked paths, 69 shared payload entries, 40 payload assemblies, 15 matched packages, four original legal files, 15 source revision strings and 207 idempotency hashes. Distribution publication generated and verified five checksums. The [distribution artifact](https://github.com/zbalkan/Terminals/actions/runs/46701226124/artifacts/15515937143) and [dependency evidence artifact](https://github.com/zbalkan/Terminals/actions/runs/46701226124/artifacts/15517187894) were confirmed available and unexpired. This is CI log and artifact metadata evidence, not independent archive extraction, license clearance or release publication. The final release SHA must be assessed separately.

On 1 December 2026, the user authorised fast-forward integration of the qualified cleanup HEAD `40bd6be0fee7eed372f72b7440dfefa4271bbd4e` into master. The exact qualified commit and tree were preserved. [Post-integration master CI #46715043579](https://github.com/zbalkan/Terminals/actions/runs/46715043579) was queued at verification. Interactive acceptance and independent artifact/licensing assessment remain outstanding.


### Final development baseline (1 December 2026)

Master `34f1b4552823200018ba81da48b12223b3680f9e` includes CP-01–03 after CU-01–08. [CI #46739626695](https://github.com/zbalkan/Terminals/actions/runs/46739626695) passed all four jobs, with 517 tests passed, zero failed and one historical DPAPI skip. This is automated development qualification, not independent artifact inspection, licence clearance or interactive acceptance. See the active roadmap for remaining gates.


### T03 integrated baseline

Master `5c8b4444404b8efb0ce9200e025099e591144339`; [candidate CI #46746779548](https://github.com/zbalkan/Terminals/actions/runs/46746779548) passed all four jobs (524 passed, zero failed, one historical DPAPI skip). [Post-integration CI #46747790610](https://github.com/zbalkan/Terminals/actions/runs/46747790610) passed all four jobs (524 passed, zero failed, one historical DPAPI skip). Interactive acceptance and independent distribution/licence assessment remain outstanding.


## Exact-runtime-package advisory qualification (1 December 2026)

Temporary qualification-only branch `test/distribution-licence-qualification` at commit `75ef5c2cb79eedbd7ec6f71bb4933509fb8104cc` ran [OSV exact-version batch query #46751949545](https://github.com/zbalkan/Terminals/actions/runs/46751949545). The single Windows job passed. The log shows 15 queries for the exact distributed NuGet package names and versions, each with **zero matching OSV advisories**, and reports “active advisory matches: 0”. This establishes only the reported results from OSV at query time; it does not prove that the dependencies are vulnerability-free, nor does it cover unpublished issues, non-NuGet executables, native prerequisites, or embedded source.

The same branch and SHA passed the independent standard [CI #46751949342](https://github.com/zbalkan/Terminals/actions/runs/46751949342), with four successful jobs: general/file tests, LocalDB/database tests, Inno/portable packaging and validated distribution publication. The temporary workflow introduces no production code or dependency changes. The permanent release reference remains master `5c8b4444404b8efb0ce9200e025099e591144339`; its [post-integration CI #46747790610](https://github.com/zbalkan/Terminals/actions/runs/46747790610) passed all four jobs.

Independent review of the master artifacts (distribution artifact 15541202396 and dependency-evidence artifact 15541881834, from the same run) reported agreement of five published checksums, 40 portable assemblies and four original package legal files, and integrity checks for project, PacketDotNet and ZedGraph source archives. These are development artifact findings, not final 5.0.0 acceptance. Separate Windows verification of ZedGraph LGPL replacement and original-source and generated-COM redistribution terms remains outstanding.


### ZedGraph replacement candidate (2 December 2026)

The `refactor/replace-zedgraph-with-framework-charts` branch now uses the .NET Framework 4.8.1 Chart control for Ping and Traceroute. The replacement retains both series, averages, axes, history and hop data; two real-control regression tests pass. Shared appearance/zoom/pan logic was consolidated without an external chart package. The branch was squashed to `30d09818e4a8ccef64293d39f5f28939434458fb` from master `5c8b444`; candidate [CI #46973363499](https://github.com/zbalkan/Terminals/actions/runs/46973363499) must pass before integration.

Independent inspection of [successful pre-refactor CI #46915997219](https://github.com/zbalkan/Terminals/actions/runs/46915997219), distribution artifact 15622419968 and dependency-evidence artifact 15623043957, verified four SHA-256SUMS entries, 26 matching portable DLL digests, 14 runtime package identities and notices, three original packaged legal files, PacketDotNet corresponding-source archive, and absence of ZedGraph assemblies, satellites, source archive and active licence section. `System.Windows.Forms.DataVisualization.dll` is referenced as a framework assembly and is not bundled. The one remaining ZedGraph notice is historical attribution. Installer staging and silent install/uninstall passed in CI; independent installer extraction remains outstanding for T05. ZedGraph-specific LGPL replacement remains relevant only to historical distributions that include the library. Old inventory tables and candidate counts elsewhere in this document describe dated historical evidence, not the current distribution. Office2007Helpers.cs remains unchanged by owner decision.


Integration update: master advanced to `30d09818e4a8ccef64293d39f5f28939434458fb` by explicit owner instruction without waiting for candidate CI. Earlier artifact evidence remains pre-refactor evidence; exact integrated artifact qualification remains outstanding.


## Exact integrated master artifact inspection (3 December 2026)

Master `8ddce473a2397b36da487a8b65d52d09565599cb`, [CI #47173581390](https://github.com/zbalkan/Terminals/actions/runs/47173581390): 535 passed, zero failed, one historical DPAPI skip. Independently downloaded distribution 15758814479 and dependency evidence 15758159182; both ZIP CRC checks and outer SHA-256 matched GitHub metadata (`774ce4a71005fa4d916d76c8e5482e1fa21e0c5d49c33d051516d45598a1ee8d`, `5f2d38615e5d84884e3f773361c0f7e90220ffc97f1d03e3a7ceb88b712a31c3`). All four SHA256SUMS entries matched; portable ZIP contains 55 entries, 14 matched runtime packages and 26 matching assembly digests. All three original package legal files occur in notices after BOM/line-ending/outer-whitespace normalisation. Project licence and notices match archived source. Source ZIP CRC and commit comments match master and PacketDotNet `690707ce56d6e9c266daf6236c4f76ac5035334c`; 1259 and 492 entries respectively. PacketDotNet project, licence and public upstream packetnet.snk present. No ZedGraph, bundled DataVisualization DLL, native mstscax.dll, external client executables or Npcap in portable payload. Filename-based signing-key screening found no matching extensions in project source; not a comprehensive secret clearance. Independent installer extraction, final vulnerability query and source completeness/provenance qualification remain outstanding. Development version 4.0.1, not final 5.0.0.


## Final runtime advisory and licence evidence (6 December 2026)

Master `2f9fe61a506e9e7dea732f83bf70fe019e8be9db` passed [CI #47699440357](https://github.com/zbalkan/Terminals/actions/runs/47699440357) on all four jobs. [Distribution artifact 16008133532](https://github.com/zbalkan/Terminals/actions/runs/47699440357/artifacts/16008133532) and [dependency evidence 16008566351](https://github.com/zbalkan/Terminals/actions/runs/47699440357/artifacts/16008566351) are the same-run development evidence, not final 5.0.0 artifacts. Qualification-only commit `e0e8e13053bf6cec669f93dec169b0e197f0587d` ran [OSV CI #47700123473](https://github.com/zbalkan/Terminals/actions/runs/47700123473) at 20:50 UTC: all 14 exact distributed NuGet versions queried, zero matches. [JSON evidence](https://github.com/zbalkan/Terminals/actions/runs/47700123473/artifacts/16008518021). This does not establish absence of vulnerabilities outside the queried versions.

The [HexBox 2.1.0 package](https://www.nuget.org/packages/Be.Windows.Forms.HexBox.Net8/2.1.0) declares MIT, copyright 2011–2025 Bernhard Elbl, owner harborsiem. The current notices retain the package copyright and MIT text. Exact fork source URL remains unverified; MIT does not require corresponding-source delivery. The [Inno Setup 7.1.1 licence](https://github.com/jrsoftware/issrc/blob/is-7_1_1/license.txt) was retrieved and expressly permits commercial use and redistribution subject to its conditions. Product acknowledgement is optional. The [commercial purchase request](https://jrsoftware.org/inno-setup/purchase) remains separate from the open-source grant. No replacement is warranted for either dependency on this evidence.

The retained Office2007Helpers.cs header identifies Phil Wright but contains no explicit licence grant. A generic CodeProject licence or current Krypton licence does not establish the terms of this historical file. Generated MSTSC wrapper terms and unverified artwork/embedded-source provenance remain open; no legal clearance is asserted. Interactive Windows acceptance and final signing/support decisions remain separate gates.


## Integrated TCP scanner simplification (7 December 2026)

Master `ef4e8693fbad1158dc5720737e946d0ba73bf70d`, [CI #47828775342](https://github.com/zbalkan/Terminals/actions/runs/47828775342), passed all four jobs (585 passed, zero failed, one historical DPAPI skip). [Distribution candidate 16064165746](https://github.com/zbalkan/Terminals/actions/runs/47828775342/artifacts/16064165746) and [dependency evidence 16063706349](https://github.com/zbalkan/Terminals/actions/runs/47828775342/artifacts/16063706349) were confirmed available. This is CI and artifact metadata evidence, not independent archive extraction. The OSV result from 6 December remains dated baseline evidence; no dependency changes occurred in C01 or S15–S19. The final release SHA still requires R3/R4 qualification. S15–S19 candidate `1a0824eafee702788ed78b5f75b369927bc0f1f8` passed [CI #47885094807](https://github.com/zbalkan/Terminals/actions/runs/47885094807) (594 passed, one historical skip); owner-approved fast-forward integration completed on 7 December 2026. Post-integration master CI not yet visible at verification.
