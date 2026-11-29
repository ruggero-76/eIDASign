Set fso = CreateObject("Scripting.FileSystemObject")
Set sh = CreateObject("WScript.Shell")

lnkPath = sh.SpecialFolders("Desktop") & "\eIDASign.lnk"
If fso.FileExists(lnkPath) Then fso.DeleteFile lnkPath, True

On Error Resume Next
sh.RegDelete "HKCU\Software\Classes\SystemFileAssociations\.pdf\shell\eIDASign\command\"
sh.RegDelete "HKCU\Software\Classes\SystemFileAssociations\.pdf\shell\eIDASign\"
On Error GoTo 0

MsgBox "Collegamento Desktop e voce del menu contestuale rimossi correttamente.", 64, "eIDASign Portable"
