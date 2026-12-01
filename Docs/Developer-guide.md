# Developer guide

## Build environment

Use Windows with Visual Studio/MSBuild, the .NET Framework 4.8.1 targeting pack, and Windows x86 Remote Desktop ActiveX available for wrapper generation. For packaging, install Inno Setup 7 or set INNO_ISCC_PATH to the compiler executable. Use the supported PowerShell environment from Visual Studio Developer PowerShell.

The solution is Source/Terminals.sln. Build/Build.ps1 performs clean restore, Release build and both distribution packages. Build/PackageFiles.ps1 is the authoritative shared payload. Generated interop wrappers and restored packages are build outputs, not checked-in binaries.

## Qualification

GitHub Actions runs the Release build, database and file/general MSTest partitions, packaging checks, installer safety tests, dependency evidence and source archives. The database partition uses SQL Server LocalDB. Inspect the exact-SHA workflow evidence before integrating or publishing a change.

The separate [interactive UI smoke tests](../Source/Tests.UI/README.md) require a Windows interactive desktop; compiling them in CI does not execute them. Real connection acceptance requires the corresponding remote services and independently installed clients.

## Contribution and release

Keep changes focused, preserve historical persistence and migration contracts, and include regression tests for correctness fixes. Use [the current packaging transition procedure](Inno-packaging-transition.md). Versioning, signing, final licensing checks and release publication require explicit release preparation. Do not publish historical upstream MSI or Chocolatey packages.

## Project structure

Terminals contains the desktop UI, persistence and tools; Terminals.Common defines connection contracts; Terminals.External contains retained shared helpers and rendering. Five first-party plugin projects provide RDP, PuTTY, VNC, HTTPS and Citrix Workspace support. Tests and Tests.UI provide automated and interactive coverage respectively. See [plugin development](WriteNewPlugin.md).

For third-party dependencies and required external applications consult [the notices](../THIRD-PARTY-NOTICES.txt) and [system requirements](System-Requirements.md), rather than a historical list of removed libraries.

## Coding rules
* Follow the repository .editorconfig.
* Indent with four spaces.
* Fields should be declared private and above all methods.
* Put curly brackets on a new line and close it in the same indentation.
* Keep classes small up to maximum 500 lines
* Keep methods small up to maximum 35 lines
* Use usings as much as possible and remove not used usings 
* Members order: constants and statics, fields, properties, events, constructors, methods.
* When using an if condition with one statement, put the statement on the next line.

```cs
 if (true)
       DoSomething();
```

* When using an if condition with one statement after if condition and else condition, curly brackets are optional.

```cs
if(true)
       DoSomething();
   else
       DoSomethingElse();
```

* When using an if condition with curly brackets, use curly brackets for all attached conditions

```cs
   if (true)
   {
       x++;
       DoSomething();
   }
   else
   {
       DoSomethingElse();
   }
```

* After an if, while, for each or other conditions that can use curly brackets, leave an empty line.

```cs
if (true)
      DoSomething();

x++;
foreach(String s in stringArray)
{
    Debug.Print(s);
}
   
   DoTheNextThing();
```

* Use String.Format when possible.
* Use String.Empty instead of "", use String.IsNullOrEmpty() instead of (x == null | x = "").
