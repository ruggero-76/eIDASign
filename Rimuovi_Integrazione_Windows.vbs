Set fso = CreateObject("Scripting.FileSystemObject")
Set sh = CreateObject("WScript.Shell")

lnkPath = sh.SpecialFolders("Desktop") & "\eIDASign.lnk"
If fso.FileExists(lnkPath) Then fso.DeleteFile lnkPath, True

exts = Array(".pdf", ".p7m", ".xml")
On Error Resume Next
For Each ext In exts
    sh.RegDelete "HKCU\Software\Classes\SystemFileAssociations\" & ext & "\shell\eIDASign\command\"
    sh.RegDelete "HKCU\Software\Classes\SystemFileAssociations\" & ext & "\shell\eIDASign\"
Next
On Error GoTo 0

MsgBox "Collegamento Desktop e voci del menu contestuale rimossi correttamente.", 64, "eIDASign Portable"
