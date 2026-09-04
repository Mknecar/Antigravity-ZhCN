Set WshShell = CreateObject("WScript.Shell")
Set fso = CreateObject("Scripting.FileSystemObject")
scriptDir = fso.GetParentFolderName(WScript.ScriptFullName)
updaterScript = fso.BuildPath(fso.GetParentFolderName(scriptDir), "updater\index.js")
cmd = "node """ & updaterScript & """"
WshShell.Run cmd, 0, False