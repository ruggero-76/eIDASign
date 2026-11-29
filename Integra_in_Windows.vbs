Set fso = CreateObject("Scripting.FileSystemObject")
Set sh = CreateObject("WScript.Shell")
dir = fso.GetParentFolderName(WScript.ScriptFullName)
exePath = dir & "\eIDASign.exe"
icoPath = dir & "\Ceralacca_e.ico"

If Not fso.FileExists(exePath) Then
    MsgBox "Errore: eIDASign.exe non trovato nella cartella corrente.", 16, "eIDASign"
    WScript.Quit
End If

' 1. Collegamento sul Desktop
lnkPath = sh.SpecialFolders("Desktop") & "\eIDASign.lnk"
Set lnk = sh.CreateShortcut(lnkPath)
lnk.TargetPath = exePath
lnk.WorkingDirectory = dir
lnk.IconLocation = icoPath & ",0"
lnk.Description = "eIDASign - Firma Digitale PAdES-LTV e Verifica eIDAS"
lnk.Save

' 2. Menu contestuale utente corrente (tasto destro sui PDF, senza Admin)
baseKey = "HKCU\Software\Classes\SystemFileAssociations\.pdf\shell\eIDASign"
sh.RegWrite baseKey & "\", "Firma con eIDASign", "REG_SZ"
sh.RegWrite baseKey & "\Icon", """" & icoPath & """", "REG_SZ"
sh.RegWrite baseKey & "\command\", """" & exePath & """ ""%1""", "REG_SZ"

MsgBox "Integrazione completata!" & vbCrLf & vbCrLf & "- Creato collegamento 'eIDASign' sul Desktop" & vbCrLf & "- Aggiunta voce 'Firma con eIDASign' al tasto destro sui file PDF", 64, "eIDASign Portable"
