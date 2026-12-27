# Compila il programma e crea il setup: pacchetto\DK61SE-setup-v1.3.exe
$ErrorActionPreference='Stop'; $r=$PSScriptRoot; $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'; $dn="$r\strumenti\dotnet\dotnet.exe"; if(-not (Test-Path $dn)){$dn='dotnet'}
& $dn build "$r\src\DK61SE\DK61SE.csproj" -c Release -v q --nologo; if($LASTEXITCODE){exit 1}
$d="$r\pacchetto\DK61SE"; New-Item -ItemType Directory -Force $d | Out-Null; Get-ChildItem $d -File | Remove-Item; $b="$r\src\DK61SE\bin\Release\net48"
$loader=Get-ChildItem $b -Recurse -Filter WebView2Loader.dll | Where-Object { $_.FullName -match 'win-x64' -or $_.DirectoryName -eq $b } | Select-Object -First 1
Copy-Item "$b\DK61SE.exe","$b\DK61SE.exe.config","$b\Microsoft.Web.WebView2.Core.dll","$b\Microsoft.Web.WebView2.WinForms.dll",$loader.FullName $d -Force
Get-ChildItem "$r\testi\*.txt" | ForEach-Object { Get-Content $_.FullName -Encoding UTF8 | Out-File "$d\$($_.Name)" -Encoding utf8 }
Copy-Item "$r\LICENSE" "$d\LICENSE.txt"
& $dn build "$r\src\Setup\Setup.csproj" -c Release -v q --nologo; if($LASTEXITCODE){exit 1}
Copy-Item "$r\src\Setup\bin\Release\net48\DK61SE-setup-v1.3.exe" "$r\pacchetto" -Force
Get-ChildItem "$r\pacchetto" -File | Format-Table Name,Length,LastWriteTime | Out-String
Get-FileHash "$r\pacchetto\DK61SE-setup-v1.3.exe" | Format-List Hash | Out-String
