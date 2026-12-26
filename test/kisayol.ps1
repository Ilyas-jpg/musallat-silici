# Sınamalardaki kısayolları Windows'un kendi işleviyle oluşturur.
param([string]$Klasor, [ValidateSet('bulasik', 'masum')][string]$Tur)

$kabuk = New-Object -ComObject WScript.Shell

function Yap($ad, $hedef, $arguman) {
    # CreateShortcut Türkçe harfli adı bozabildiği için düz adla kurulup sonra adı değiştirilir.
    $gecici = "$Klasor\gecici.lnk"
    $k = $kabuk.CreateShortcut($gecici)
    $k.TargetPath = $hedef
    $k.Arguments = $arguman
    $k.Save()
    [IO.File]::Move($gecici, "$Klasor\$ad")
}

if ($Tur -eq 'bulasik') {
    Yap 'Fotoğraflar.lnk' "$env:WINDIR\System32\wscript.exe" 'sürücü.vbs'
    Yap 'Masum Not Defteri.lnk' "$env:WINDIR\System32\notepad.exe" ''
    Yap 'Masum Belge.lnk' "$env:WINDIR\explorer.exe" 'Ödevler'
}
else {
    Yap 'Kurulumu Başlat.lnk' "$env:WINDIR\System32\cmd.exe" '/c kurulum.bat'
    Yap 'Temizlik.lnk' "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe" '-File Araçlar\temizle.ps1'
}
