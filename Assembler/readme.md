# Assembler 

### What is this?

This folder contains the build script for Winapp2.ini and everything required by Winapp2ool to build Winapp2.ini and all of its flavors. 

### Building Winapp2.ini 

Use a tool built from the current source. In a Visual Studio developer shell with NuGet and the .NET Framework 4.8 developer pack, run these commands from the repository root.

    nuget restore winapp2ool\winapp2ool.sln -NonInteractive
    msbuild winapp2ool\winapp2ool.vbproj /p:Configuration=Release /p:PostBuildEvent=
    pwsh -File ".\Assembler\build winapp2.ps1" -ToolPath ".\winapp2ool\bin\Release\winapp2ool.exe"

The build requires atomic-output-v1 support and skips incompatible binaries, including older executables shipped in a checkout. Only an explicit -LegacyComparison with -ToolPath and -GenerateTo may run an older generator in an isolated directory. This capability check does not authenticate a binary. Use a trusted build.

The build publishes only after all flavors succeed. On failure, the previous releases stay in place and the log identifies the retained workspace. Use a new destination for -GenerateTo and keep existing files in that directory untouched.

The script regenerates the committed build artifacts in [Entries](https://github.com/MoscaDotTo/Winapp2/tree/master/Assembler/Entries): the base entries from the [EntryBuilder](https://github.com/MoscaDotTo/Winapp2/tree/master/Assembler/EntryBuilder) sources plus the BrowserBuilder and UWPBuilder generator outputs (the generators read the shared cleaning-pattern catalogs from [Scaffolds](https://github.com/MoscaDotTo/Winapp2/tree/master/Assembler/Scaffolds)),  merges them all into the base Winapp2.ini with a single strict Combine pass, and then produces each flavor from it

Running `& '.\build winapp2.ps1' -Verify` performs no build: it regenerates every artifact into a folder and byte-compares against the committed files under `Entries\`, failing the build if they don't match.

### Contributions

Contributions to Winapp2.ini or its flavors should be made to the files in this folder and its children, not to individual Winapp2.ini files. See the [contributor guidelines](https://github.com/MoscaDotTo/Winapp2/blob/master/CONTRIBUTING.md) for how to write and submit changes

# Files and Folders 

| Name | Description | 
| :-                                                                                                                          | :-                                                                                                                            |
| [`build winapp2.ps1`](https://raw.githubusercontent.com/MoscaDotTo/Winapp2/refs/heads/master/Assembler/build%20winapp2.ps1) | The build script for Winapp2.ini, Creates the base winapp2.ini and each of the flavors                                        |  
| [BleachBit](https://github.com/MoscaDotTo/Winapp2/tree/master/Assembler/BleachBit)                                          | Contains the set of Transmutation rules for the BleachBit flavor                                                              |
| [BrowserBuilder](https://github.com/MoscaDotTo/Winapp2/tree/master/Assembler/BrowserBuilder)                                | Contains the set of generative rules for Chromium and Gecko based browsers as well as the Transmutation rules to correct them |
| [CCleaner](https://github.com/MoscaDotTo/Winapp2/tree/master/Assembler/CCleaner)                                            | Contains the set of Transmutation rules for the CCleaner flavor                                                               |
| [CCleaner7](https://github.com/MoscaDotTo/Winapp2/tree/master/Assembler/CCleaner7)                                          | Contains the set of Transmutation rules which convert the CCleaner flavor into the CCleaner 7 format                          |
| [Entries](https://github.com/MoscaDotTo/Winapp2/tree/master/Assembler/Entries)                                              | Contains the generated build artifacts merged into Winapp2.ini. Do not edit; regenerated from the sources on every build     |
| [EntryBuilder](https://github.com/MoscaDotTo/Winapp2/tree/master/Assembler/EntryBuilder)                                    | Contains the source files for all base entries, comprising the bulk of Winapp2.ini; EntryBuilder's shorthand is optional here |
| [Scaffolds](https://github.com/MoscaDotTo/Winapp2/tree/master/Assembler/Scaffolds)                                          | Contains the shared cleaning-pattern catalogs (WebView2, QtWebEngine) used by EntryBuilder and UWPBuilder                     |
| [SystemNinja](https://github.com/MoscaDotTo/Winapp2/tree/master/Assembler/SystemNinja)                                      | Contains the set of Transmutation rules for the System Ninja flavor                                                           |
| [Tron](https://github.com/MoscaDotTo/Winapp2/tree/master/Assembler/Tron)                                                    | Contains the set of Transmutation rules for the Tron flavor                                                                   |
| [UWP](https://github.com/MoscaDotTo/Winapp2/tree/master/Assembler/UWP)                                                      | Contains the AppInfo definitions and scaffold used by UWPBuilder to generate entries for Microsoft Store apps                 |