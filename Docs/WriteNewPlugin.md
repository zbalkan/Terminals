# Connection plugin development

Build a .NET Framework 4.8.1 class library compatible with the x86 host, named Terminals.Plugins.*.dll, referencing Terminals.Common.

Implement [IConnectionPlugin](../Source/Terminals.Common/Connections/IConnectionPlugin.cs). Supply a unique protocol identifier (PortName), port, icon, a factory for new disconnected connections, serialisable protocol options and factories for their editing controls. Controls implement IProtocolOptionsControl; return an empty array when no controls are needed.

Deploy the assembly and its required dependencies in a dedicated subdirectory of Plugins beside Terminals.exe. The loader discovers matching assemblies in these subdirectories and instantiates concrete plugin types. Provide a public parameterless constructor. Multiple plugin types may share an assembly, but duplicate protocol identifiers are rejected by the connection manager.

Use the shipped plugin projects as examples. Test loading, option persistence and actual connection behaviour against the intended host version. Plugins execute within the application process; install only trusted assemblies.

For diagnostics see [PluginsLoader](../Source/Terminals/Connections/PluginsLoader.cs) and [ConnectionManager](../Source/Terminals/Connections/ConnectionManager.cs).
