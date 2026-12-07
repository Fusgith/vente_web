' Ouvre l'atelier du concepteur de Vente Web sans fenetre noire.
' Si l'atelier n'est pas encore construit, le construit d'abord (compilateur C# de Windows).
Set shell = CreateObject("WScript.Shell")
Set fso = CreateObject("Scripting.FileSystemObject")
dossier = fso.GetParentFolderName(WScript.ScriptFullName)
exe = dossier & "\Source\tools\atelier\VenteWeb-Atelier.exe"
script = dossier & "\Source\tools\atelier\construire-atelier.ps1"

If fso.FileExists(exe) Then
    shell.Run """" & exe & """", 1, False
ElseIf fso.FileExists(script) Then
    shell.Run "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File """ & script & """ -Ouvrir", 0, False
Else
    MsgBox "Fichier introuvable :" & vbCrLf & exe, 16, "Vente Web"
    WScript.Quit 1
End If
