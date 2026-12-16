' Ouvre l'atelier du concepteur de Vente Web sans fenetre noire.
' Le construit d'abord (compilateur C# de Windows) s'il n'existe pas encore ou si son code a change.
Set shell = CreateObject("WScript.Shell")
Set fso = CreateObject("Scripting.FileSystemObject")
sources = fso.GetParentFolderName(WScript.ScriptFullName) & "\Source\tools\atelier"
exe = sources & "\VenteWeb-Atelier.exe"
script = sources & "\construire-atelier.ps1"

If Not fso.FileExists(script) Then
    MsgBox "Fichier introuvable :" & vbCrLf & script, 16, "Vente Web"
    WScript.Quit 1
End If

aConstruire = Not fso.FileExists(exe)
If Not aConstruire Then
    For Each fichier In fso.GetFolder(sources).Files
        extension = LCase(fso.GetExtensionName(fichier.Name))
        If (extension = "cs" Or extension = "ps1") And fichier.DateLastModified > fso.GetFile(exe).DateLastModified Then aConstruire = True
    Next
End If

If aConstruire Then
    shell.Run "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File """ & script & """ -Ouvrir", 0, False
Else
    shell.Run """" & exe & """", 1, False
End If
