[Setup]
AppId=TellbookOfflineUnreal
AppName=Tellbook AI
AppVersion=0.1.0
DefaultDirName={localappdata}\Programs\Tellbook Unreal
DefaultGroupName=Tellbook AI
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0
OutputDir={#OutDir}
OutputBaseFilename=Tellbook-Unreal-Setup
Compression=lzma2
SolidCompression=yes
UninstallDisplayIcon={app}\Tellbook.exe
[Files]
Source: "{#GameDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\Tellbook AI"; Filename: "{app}\Tellbook.exe"; WorkingDir: "{app}"
[Run]
Filename: "{app}\Engine\Extras\Redist\en-us\UEPrereqSetup_x64.exe"; Parameters: "/quiet /norestart"; StatusMsg: "Installing Unreal prerequisites..."; Check: FileExists(ExpandConstant('{app}\Engine\Extras\Redist\en-us\UEPrereqSetup_x64.exe'))
