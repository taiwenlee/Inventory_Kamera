; Inno Setup script for Inventory Kamera.
;
; Version is injected by the build (release.yml) via the command line, e.g.
;   ISCC /DAppVersion=1.4.5 installer\InventoryKamera.iss
; It needs the two setup files listed under [Files] in installer\redist; release.yml downloads them.
; Falling back to 0.0.0 for a bare local compile so the script still builds.
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

#define AppName "Inventory Kamera"
#define AppExeName "InventoryKamera.exe"
#define AppPublisher "taiwenlee"
#define AppURL "https://github.com/taiwenlee/Inventory_Kamera"

[Setup]
; AppId uniquely identifies this application for upgrade-in-place and uninstall tracking.
; It must stay constant across all future releases -- do NOT regenerate it.
AppId={{425C7575-32DA-4BD0-9BBC-A653F5124774}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}/issues
AppUpdatesURL={#AppURL}/releases

; Per-user install: no install-time UAC prompt, and the install directory stays user-writable
; so the app's relative writes (./logging, GOOD exports next to the exe) keep working. The app
; still self-elevates at runtime via its requireAdministrator manifest -- install privilege and
; run privilege are independent.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#AppName}
; Ask for a folder on new installs only: choosing another one while updating would leave the old copy behind.
DisableDirPage=auto
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes

OutputDir=Output
OutputBaseFilename=InventoryKamera-Setup-{#AppVersion}
SetupIconFile=..\InventoryKamera\Item_Special_Kamera.ico
WizardStyle=modern
Compression=lzma2
SolidCompression=yes

; The app is published -r win-x64; only install/run on 64-bit Windows.
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
; Offered only when missing (see [Code]). Each one shows its own Windows permission prompt.
Name: "vigembus"; Description: "ViGEmBus virtual controller driver (needed to scan)"; GroupDescription: "Missing requirements:"; Check: NeedsViGEmBus
Name: "vcredist"; Description: "Microsoft Visual C++ runtime (needed to read text)"; GroupDescription: "Missing requirements:"; Check: NeedsVCRedist

[Files]
; Grabs the whole publish output: the single-file InventoryKamera.exe plus the loose
; tessdata\*.traineddata (single-file can't embed those since they're None/CopyToOutput content).
Source: "..\publish\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "ViGEmBus-LICENSE.txt"; DestDir: "{app}\licenses"; Flags: ignoreversion
Source: "redist\ViGEmBus_1.22.0_x64_x86_arm64.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall; Tasks: vigembus
Source: "redist\vc_redist.x64.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall; Tasks: vcredist

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
; runas: both install system-wide, so they need admin even though this setup doesn't.
Filename: "{tmp}\vc_redist.x64.exe"; Parameters: "/install /passive /norestart"; Verb: runas; StatusMsg: "Installing the Visual C++ runtime..."; Flags: shellexec waituntilterminated; Tasks: vcredist
Filename: "{tmp}\ViGEmBus_1.22.0_x64_x86_arm64.exe"; Parameters: "/qn /norestart"; Verb: runas; StatusMsg: "Installing the ViGEmBus driver..."; Flags: shellexec waituntilterminated; Tasks: vigembus
; shellexec: the app requires admin, and only a shell launch can show the UAC prompt (else error 740).
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent shellexec

[Code]
const
  // Setup's own registry entry for this app: the AppId above plus "_is1".
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{425C7575-32DA-4BD0-9BBC-A653F5124774}_is1';

function NeedsViGEmBus: Boolean;
begin
  Result := not RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\ViGEmBus');
end;

// Tesseract's DLLs need the 2019 (14.20) or newer x64 runtime.
function NeedsVCRedist: Boolean;
var
  Installed, Minor: Cardinal;
begin
  Result := not (RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64', 'Installed', Installed)
    and (Installed = 1)
    and RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64', 'Minor', Minor)
    and (Minor >= 20));
end;

// If a copy is already installed, offer to update/repair or uninstall it before the wizard opens.
function InitializeSetup(): Boolean;
var
  Uninstaller, InstalledVersion: String;
  Labels: TArrayOfString;
  ResultCode: Integer;
begin
  Result := True;
  if WizardSilent then Exit;

  if not RegQueryStringValue(HKCU, UninstallKey, 'UninstallString', Uninstaller) then Exit;
  Uninstaller := RemoveQuotes(Uninstaller);
  // The folder was deleted by hand: treat it as a new install.
  if not FileExists(Uninstaller) then Exit;

  if not RegQueryStringValue(HKCU, UninstallKey, 'DisplayVersion', InstalledVersion) then
    InstalledVersion := 'unknown';

  // Filled in here because a script line can't start with "[": Inno Setup reads that as a section name.
  SetArrayLength(Labels, 2);
  if InstalledVersion = '{#AppVersion}' then
    Labels[0] := '&Repair'#13#10'Reinstall this version in the same folder. Your settings are kept.'
  else
    Labels[0] := '&Install version {#AppVersion}'#13#10'Replace the installed version in the same folder. Your settings are kept.';

  Labels[1] := '&Uninstall'#13#10'Remove {#AppName} from this PC.';

  case TaskDialogMsgBox('{#AppName} is already installed',
                        'Installed version: ' + InstalledVersion + #13#10'Close {#AppName} before you continue.',
                        mbInformation, MB_YESNOCANCEL, Labels, 0) of
    IDYES:
      Result := True;
    IDNO:
      begin
        Result := False;
        // The uninstaller asks for confirmation itself.
        if not Exec(Uninstaller, '', '', SW_SHOWNORMAL, ewNoWait, ResultCode) then
          MsgBox('Could not start the uninstaller: ' + SysErrorMessage(ResultCode), mbError, MB_OK);
      end;
  else
    Result := False;
  end;
end;
