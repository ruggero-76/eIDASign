[Setup]
AppId={{8E4A9D21-5F3B-4C8A-9E12-7B4D10EIDASIGN}
AppName=eIDASign
AppVersion=1.2
AppVerName=eIDASign 1.2
AppPublisher=Ruggero Del Vecchio
DefaultDirName={autopf}\eIDASign
DefaultGroupName=eIDASign
AllowNoIcons=yes
LicenseFile=eIDASign_1.2_Portable\LEGGIMI.txt
OutputDir=Output
OutputBaseFilename=eIDASign_Setup_1.2
SetupIconFile=eIDASign_1.2_Portable\Ceralacca_e.ico
UninstallDisplayIcon={app}\Ceralacca_e.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
MinVersion=6.1sp1
PrivilegesRequired=admin
UsedUserAreasWarning=no

[Languages]
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "contextmenu"; Description: "Aggiungi 'Firma con eIDASign' al menu tasto destro sui file PDF, P7M e XML"; GroupDescription: "Integrazione Esplora Risorse:"; Flags: checkedonce

[InstallDelete]
Type: files; Name: "{autodesktop}\eIDASign.lnk"
Type: files; Name: "{userdesktop}\eIDASign.lnk"
Type: files; Name: "{commondesktop}\eIDASign.lnk"

[Files]
Source: "eIDASign_1.2_Portable\eIDASign.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "eIDASign_1.2_Portable\Ceralacca_e.pdf"; DestDir: "{app}"; Flags: ignoreversion
Source: "eIDASign_1.2_Portable\Ceralacca_e.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "eIDASign_1.2_Portable\LEGGIMI.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "eIDASign_1.2_Portable\*.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "eIDASign_1.2_Portable\*.TTF"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{group}\eIDASign"; Filename: "{app}\eIDASign.exe"; IconFilename: "{app}\Ceralacca_e.ico"
Name: "{group}\Leggimi e Istruzioni"; Filename: "{app}\LEGGIMI.txt"
Name: "{group}\Disinstalla eIDASign"; Filename: "{uninstallexe}"
Name: "{autodesktop}\eIDASign 1.2"; Filename: "{app}\eIDASign.exe"; IconFilename: "{app}\Ceralacca_e.ico"; Tasks: desktopicon

[Registry]
Root: HKCR; Subkey: "SystemFileAssociations\.pdf\shell\eIDASign"; ValueType: string; ValueName: ""; ValueData: "Firma con eIDASign"; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKCR; Subkey: "SystemFileAssociations\.pdf\shell\eIDASign"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\Ceralacca_e.ico"""; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKCR; Subkey: "SystemFileAssociations\.pdf\shell\eIDASign\command"; ValueType: string; ValueName: ""; ValueData: """{app}\eIDASign.exe"" ""%1"""; Flags: uninsdeletekey; Tasks: contextmenu

Root: HKCR; Subkey: "SystemFileAssociations\.p7m\shell\eIDASign"; ValueType: string; ValueName: ""; ValueData: "Firma con eIDASign"; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKCR; Subkey: "SystemFileAssociations\.p7m\shell\eIDASign"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\Ceralacca_e.ico"""; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKCR; Subkey: "SystemFileAssociations\.p7m\shell\eIDASign\command"; ValueType: string; ValueName: ""; ValueData: """{app}\eIDASign.exe"" ""%1"""; Flags: uninsdeletekey; Tasks: contextmenu

Root: HKCR; Subkey: "SystemFileAssociations\.xml\shell\eIDASign"; ValueType: string; ValueName: ""; ValueData: "Firma con eIDASign"; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKCR; Subkey: "SystemFileAssociations\.xml\shell\eIDASign"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\Ceralacca_e.ico"""; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKCR; Subkey: "SystemFileAssociations\.xml\shell\eIDASign\command"; ValueType: string; ValueName: ""; ValueData: """{app}\eIDASign.exe"" ""%1"""; Flags: uninsdeletekey; Tasks: contextmenu

[Run]
Filename: "{app}\eIDASign.exe"; Description: "{cm:LaunchProgram,eIDASign}"; Flags: nowait postinstall skipifsilent
