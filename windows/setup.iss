[Setup]
AppId=io.github.natural12341.taipage
AppName=Tape Edge
AppVersion=1.0.1
AppPublisher=Матвей Фролов
AppPublisherURL=https://github.com/natural12341/taipage
AppSupportURL=https://github.com/natural12341/taipage/blob/main/CONTACT.md
AppUpdatesURL=https://github.com/natural12341/taipage/releases/latest
DefaultDirName={localappdata}\Programs\Tape Edge
DefaultGroupName=Tape Edge
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19045
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
DisableWelcomePage=yes
WizardStyle=modern
SetupIconFile=Edge.ico
UninstallDisplayIcon={app}\TapeEdge.exe
UninstallDisplayName=Tape Edge
VersionInfoVersion=1.0.1.0
VersionInfoDescription=Tape Edge · Установка
OutputDir=..\build
OutputBaseFilename=TapeEdge-Setup
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
SetupMutex=Local\TapeEdgeSetupTaipage

[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[Messages]
WizardSelectTasks=Установка Tape Edge
SelectTasksDesc=Музыка и задачи у края экрана
SelectTasksLabel2=Ярлык в меню «Пуск» будет создан автоматически. Выберите дополнительные параметры и нажмите «Установить».
FinishedHeadingLabel=Tape Edge установлен
FinishedLabel=Наведите курсор на белую точку у правого края экрана. Нажмите Ctrl + Alt + M, чтобы открыть плеер. Доступ к данным Codex можно включить в настройках.

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"
Name: "autostart"; Description: "Запускать Tape Edge при входе в Windows"; Flags: unchecked

[Files]
Source: "bin\TapeEdge.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\PRIVACY.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\TERMS.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\CONTACT.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Tape Edge"; Filename: "{app}\TapeEdge.exe"; Parameters: "--summon"; WorkingDir: "{app}"; HotKey: "ctrl+alt+m"
Name: "{userdesktop}\Tape Edge"; Filename: "{app}\TapeEdge.exe"; Parameters: "--summon"; WorkingDir: "{app}"; Tasks: desktopicon
Name: "{userstartup}\Tape Edge (taipage)"; Filename: "{app}\TapeEdge.exe"; Parameters: "--startup"; WorkingDir: "{app}"; Tasks: autostart

[InstallDelete]
Type: files; Name: "{userstartup}\Tape Edge (taipage).lnk"; Check: RemoveOwnStartup

[Run]
Filename: "{app}\TapeEdge.exe"; Parameters: "--summon"; Description: "Открыть Tape Edge"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[Code]
function RemoveOwnStartup(): Boolean;
var
  Shell, Shortcut: Variant;
  LinkPath: String;
begin
  Result := False;
  LinkPath := ExpandConstant('{userstartup}\Tape Edge (taipage).lnk');
  if WizardIsTaskSelected('autostart') or not FileExists(LinkPath) then Exit;
  try
    Shell := CreateOleObject('WScript.Shell');
    Shortcut := Shell.CreateShortcut(LinkPath);
    Result := CompareText(Shortcut.TargetPath, ExpandConstant('{app}\TapeEdge.exe')) = 0;
  except
    Log('Could not inspect the existing startup shortcut. Keeping it.');
  end;
end;
