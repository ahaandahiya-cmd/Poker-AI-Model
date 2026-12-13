# Tellbook for Unreal Engine 5.9

This development project adds a 3D Windows client to the existing offline Texas Hold'em game. The existing desktop app is the playable reference build. The Unreal editor and shipping targets compile with UE 5.9.0. Windows asset cooking has been verified.

## Run the independent game engine

From the repository root on Windows 10/11 with .NET Framework and Python 3 installed:

```powershell
.\UnrealGame\Build-Bridge.ps1
python .\UnrealGame\Tests\test_bridge.py
```

The bridge compiles the shared Holdem.cs, HoldemStore.cs and HoldemPolicy.cs. Each command loads the saved game, validates the turn and revision, and atomically commits a legal action. The Unreal process only receives a player-visible view. Pass-and-play requires a fresh ready token after each handoff. The local database contains authoritative private game state and should be treated as a private file. Use TELLBOOK_DATA_DIR to set an isolated data directory for tests. Normal play uses %LOCALAPPDATA%\Tellbook\Unreal.

Solo uses two seats. Four-player and local tables use four. A guest may hand their active seat to the AI. Each session starts with 1,000 non-redeemable points per seat before blinds. Starting another table preserves completed-hand statistics.

## Open the Windows client

1. Install Unreal Engine 5.9 and the matching Visual Studio C++ game-development toolchain and Windows SDK. This machine reserves D:\Unreal\UE_5.9 for the engine. The launcher installer and the engine have separate installation locations.
2. Run Build-Bridge.ps1, then open Tellbook.uproject and let Unreal compile the C++ module. Play the default Entry map. All of the room geometry and widgets are created in C++.
3. Build-Bridge.ps1 also stages the project’s supplied Google Sans fonts when present under assets/fonts. UMG uses its bundled default typeface when they are unavailable.

## Package

For a standalone game build, open PowerShell in the repository root and run the following. The build prints the path to the packaged Windows executable upon success.

```powershell
.\UnrealGame\Package-Windows.ps1 -GameOnly
```

UE 5.9.0 excludes MSVC 14.51. With Visual Studio 2026 Build Tools, install the latest serviced **MSVC Build Tools v14.50 for x64/x86** under **Individual components**. The engine also needs a supported Windows SDK.

Install Inno Setup 6 for the installer step. From the repository root:

```powershell
.\UnrealGame\Package-Windows.ps1 -EngineRoot 'D:\Unreal\UE_5.9'
```

The script checks the engine version, compiles the intelligence executable, runs the protocol tests and invokes Unreal AutomationTool in Shipping configuration. Successful builds produce an archived Windows game and an Inno Setup installer under dist\Unreal. The installer creates a per-user program and Start menu shortcut. Uninstall retains the player's SQLite data. To make a signed build, add -CertificateThumbprint and -TimestampServer for the authorized publisher. Only a privately held code-signing certificate can produce that publisher signature.

## AI and model versions

The Hold'em policy estimates equity by sampling unseen cards. It receives its own pocket, public board, observed bets and legal actions. The classic Kuhn model is a separate game. Adaptive Hold'em agents can optionally retain counts of public actions per human opponent on this PC. With permission from all local players, enable this in Settings. Disabling it clears the counts. Names and pocket cards are never sent to a server by this client.

Build-Bridge.ps1 also compiles Tellbook.Train.exe. With TELLBOOK_DATA_DIR set to the target Unreal profile, use its train and evaluate commands on a new candidate file. An administrator can use Tools\ModelRegistry.ps1 approve to rerun paired heads-up and four-player evaluations and sign a successful version. The install action verifies the supplied publisher fingerprint and package signature. To roll back, install a previously approved signed package. Keep the trusted publisher fingerprint separate from distributed packages. All these steps are manual and independent of gameplay.

## Development and verification log

* The local v3.2 desktop engine already had blinds, side pots, split pots, revision checks, SQLite persistence, a tested equity policy and headless training. The migration reuses these components. The existing desktop lifecycle and Hold'em tests passed, including the 1,200-hand deterministic suite.
* Windows protocol integration ran in fresh processes against temporary SQLite databases. Solo, default four-player, mixed, all-human and guest-to-AI cases passed. Tests checked point conservation, restore, privacy, stale actions, readiness revocation, reset and opt-in opponent memory deletion.
* The Unreal source defines a lit oval table, four chairs, avatar markers, card and chip movement, two camera distances, Google Sans support and a responsive UMG control panel. Both Win64 targets compiled using MSVC 14.50.35741 and Windows SDK 10.0.26100.0. AutomationTool cooked 546 packages. Final staging in the restricted work session requires write access to the engine installation. Font rendering, camera framing, animation timing, packaged FPS and clean installation await visual and runtime verification.
* The room uses procedural shapes. Production artwork, audio, final visual polish, opt-in cloud experience upload, a deployed training service and automatic signed update delivery remain outstanding. The offline client makes no network requests. The signed model tool requires publisher validation before distribution.
