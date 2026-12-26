# Building AC Pack

Build the 22 modules with the .NET 10.0.400 SDK on Windows. The source solution compiles the startup checks, settings, and logging into each plugin. It uses no existing AC Pack DLL as input. Use a clean checkout with the same game and loader reference files for byte comparisons.

Supply the path containing Sea Power.exe in place of GAME_DIRECTORY. The default reference layout expects Sea Power's Managed folder, BepInEx/core, and the AnchorChain Workshop dependency in the same Steam library. You can override ManagedPath, CorePath and AnchorPath individually. AnchorPath points to the AnchorChain.dll file.

    dotnet build src/ACPack.slnx -c Release --artifacts-path build -p:GameRoot="GAME_DIRECTORY"

Compare each assembly in build/bin/PROJECT/release with the same file under mod using SHA-256. The pack build of MeshCutOut.ACPack.dll ships under the filename MeshCutOut.dll. Its assembly identity and menu switch distinguish it from the standalone edition. A separate standalone build uses the same sources.

    dotnet build src/MeshCutOut/MeshCutOut.csproj -c Release --artifacts-path single -p:GameRoot="GAME_DIRECTORY" -p:Standalone=true

This release was built against Steam public build 26712472 with Seapower-Scripts.dll SHA-256 5E9D1A19FB48FEFDC1647EEAB028021085DC3F34D6151591EC2C6865503A8B44. Set the SDK version and reference files consistently when comparing output. Embedded textures, compiled shaders, weather fields, bow masks and guidance profiles are included with the sources. The game and loader assemblies are external dependencies.

Well Deck uses the original vessel configuration and conventions by MitcheLL600-Euromod. Version 1.1 uses a new implementation. The sky entry code and V-22 module were recovered from existing AC Pack binaries and are now compiled as C# alongside the other modules.
