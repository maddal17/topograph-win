; Topograph Windows Installer Script (Inno Setup 6)
#define MyAppName "Topograph"
#define MyAppVersion "2.0.0"
#define MyAppPublisher "Topograph"
#define MyAppExeName "Topograph.exe"
#define MyCliExeName "topograph.exe"

[Setup]
AppId={{8F2A91B4-4E21-4E2A-9B9A-3C4A22E4B710}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=TopographSetup-{#MyAppVersion}-win-x64
SetupIconFile=..\src\Topograph.App\Assets\Topograph.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ChangesAssociations=yes
ChangesEnvironment=yes

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "addtopath"; Description: "Add topograph.exe CLI to system PATH"; GroupDescription: "CLI Integration"

[Files]
Source: "..\dist\Topograph-win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKCR; Subkey: ".puml"; ValueType: string; ValueName: ""; ValueData: "Topograph.Diagram"; Flags: uninsdeletevalue
Root: HKCR; Subkey: ".plantuml"; ValueType: string; ValueName: ""; ValueData: "Topograph.Diagram"; Flags: uninsdeletevalue
Root: HKCR; Subkey: ".iuml"; ValueType: string; ValueName: ""; ValueData: "Topograph.Diagram"; Flags: uninsdeletevalue
Root: HKCR; Subkey: ".wsd"; ValueType: string; ValueName: ""; ValueData: "Topograph.Diagram"; Flags: uninsdeletevalue
Root: HKCR; Subkey: ".pu"; ValueType: string; ValueName: ""; ValueData: "Topograph.Diagram"; Flags: uninsdeletevalue
Root: HKCR; Subkey: ".bpmn"; ValueType: string; ValueName: ""; ValueData: "Topograph.BpmnDiagram"; Flags: uninsdeletevalue
Root: HKCR; Subkey: ".bpmn2"; ValueType: string; ValueName: ""; ValueData: "Topograph.BpmnDiagram"; Flags: uninsdeletevalue
Root: HKCR; Subkey: ".mmd"; ValueType: string; ValueName: ""; ValueData: "Topograph.MermaidDiagram"; Flags: uninsdeletevalue
Root: HKCR; Subkey: ".mermaid"; ValueType: string; ValueName: ""; ValueData: "Topograph.MermaidDiagram"; Flags: uninsdeletevalue

Root: HKCR; Subkey: "Topograph.Diagram"; ValueType: string; ValueName: ""; ValueData: "PlantUML Diagram"; Flags: uninsdeletekey
Root: HKCR; Subkey: "Topograph.Diagram\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"
Root: HKCR; Subkey: "Topograph.Diagram\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""

Root: HKCR; Subkey: "Topograph.BpmnDiagram"; ValueType: string; ValueName: ""; ValueData: "BPMN 2.0 Diagram"; Flags: uninsdeletekey
Root: HKCR; Subkey: "Topograph.BpmnDiagram\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"
Root: HKCR; Subkey: "Topograph.BpmnDiagram\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""

Root: HKCR; Subkey: "Topograph.MermaidDiagram"; ValueType: string; ValueName: ""; ValueData: "Mermaid Diagram"; Flags: uninsdeletekey
Root: HKCR; Subkey: "Topograph.MermaidDiagram\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"
Root: HKCR; Subkey: "Topograph.MermaidDiagram\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var
  OldPath: string;
  CliDir: string;
  NewPath: string;
begin
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('addtopath') then
  begin
    CliDir := ExpandConstant('{app}\cli');
    if RegQueryStringValue(HKEY_LOCAL_MACHINE, 'SYSTEM\CurrentControlSet\Control\Session Manager\Environment', 'Path', OldPath) then
    begin
      if Pos(Lowercase(CliDir), Lowercase(OldPath)) = 0 then
      begin
        if (Length(OldPath) > 0) and (OldPath[Length(OldPath)] <> ';') then
          NewPath := OldPath + ';' + CliDir
        else
          NewPath := OldPath + CliDir;
        RegWriteExpandStringValue(HKEY_LOCAL_MACHINE, 'SYSTEM\CurrentControlSet\Control\Session Manager\Environment', 'Path', NewPath);
      end;
    end;
  end;
end;
