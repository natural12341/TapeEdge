[Setup]
AppId=io.github.natural12341.taipage
AppName=TapeEdge
AppVersion=1.0.2
AppPublisher=Матвей Фролов
AppPublisherURL=https://github.com/natural12341/TapeEdge
AppSupportURL=https://github.com/natural12341/TapeEdge/blob/main/CONTACT.md
AppUpdatesURL=https://github.com/natural12341/TapeEdge/releases/latest
DefaultDirName={localappdata}\Programs\TapeEdge-Public
DefaultGroupName=TapeEdge
UsePreviousGroup=no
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
UninstallDisplayName=TapeEdge
VersionInfoVersion=1.0.2.0
VersionInfoDescription=TapeEdge · Установка
OutputDir=..\build
OutputBaseFilename=TapeEdge-Setup
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
SetupMutex=Local\TapeEdgeSetup

[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[Messages]
WizardSelectTasks=Установка TapeEdge
SelectTasksDesc=Музыка и задачи у края экрана
SelectTasksLabel2=Ярлык в меню «Пуск» будет создан автоматически. Выберите дополнительные параметры и нажмите «Установить».
FinishedHeadingLabel=TapeEdge установлен
FinishedLabel=Наведите курсор на белую точку у правого края экрана. Нажмите Ctrl + Alt + M, чтобы открыть плеер. Доступ к данным Codex можно включить в настройках.

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"
Name: "autostart"; Description: "Запускать TapeEdge при входе в Windows"; Flags: unchecked

[Files]
Source: "bin\TapeEdge.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\PRIVACY.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\TERMS.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\CONTACT.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\TapeEdge"; Filename: "{app}\TapeEdge.exe"; Parameters: "--summon"; WorkingDir: "{app}"; HotKey: "ctrl+alt+m"
Name: "{userdesktop}\TapeEdge"; Filename: "{app}\TapeEdge.exe"; Parameters: "--summon"; WorkingDir: "{app}"; Tasks: desktopicon
Name: "{userstartup}\TapeEdge"; Filename: "{app}\TapeEdge.exe"; Parameters: "--startup"; WorkingDir: "{app}"; Tasks: autostart

[InstallDelete]
Type: files; Name: "{userstartup}\TapeEdge.lnk"; Check: not WizardIsTaskSelected('autostart') and OwnLink('{userstartup}\TapeEdge.lnk')
Type: files; Name: "{userdesktop}\TapeEdge.lnk"; Check: not WizardIsTaskSelected('desktopicon') and OwnLink('{userdesktop}\TapeEdge.lnk')
; Remove shortcuts left by 1.0.1 only when they point to this installation.
Type: files; Name: "{userstartup}\Tape Edge (taipage).lnk"; Check: OwnLink('{userstartup}\Tape Edge (taipage).lnk')
Type: files; Name: "{userdesktop}\Tape Edge.lnk"; Check: OwnLink('{userdesktop}\Tape Edge.lnk')
Type: files; Name: "{userprograms}\Tape Edge\Tape Edge.lnk"; Check: OwnLink('{userprograms}\Tape Edge\Tape Edge.lnk')

[Run]
Filename: "{app}\TapeEdge.exe"; Parameters: "--summon"; Description: "Открыть TapeEdge"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[Code]
function OwnLink(Path: String): Boolean;
var
  Shell, Shortcut: Variant;
  LinkPath: String;
begin
  Result := False;
  LinkPath := ExpandConstant(Path);
  if not FileExists(LinkPath) then Exit;
  try
    Shell := CreateOleObject('WScript.Shell');
    Shortcut := Shell.CreateShortcut(LinkPath);
    Result := CompareText(Shortcut.TargetPath, ExpandConstant('{app}\TapeEdge.exe')) = 0;
  except
    Log('Could not inspect the existing shortcut. Keeping it.');
  end;
end;
