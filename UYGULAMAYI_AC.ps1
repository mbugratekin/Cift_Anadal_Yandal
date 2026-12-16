param([switch]$IncelemeSenaryolari,[switch]$TelefonTest)
$ErrorActionPreference = 'Stop'
if ($IncelemeSenaryolari -and $TelefonTest) { throw 'Telefon testi ve örnek veri hazırlığı birlikte başlatılmaz.' }
Set-Location -LiteralPath $PSScriptRoot
$denemeRoot = if ($env:CAPYANDAL_CALISMA_KLASORU) { [IO.Path]::GetFullPath($env:CAPYANDAL_CALISMA_KLASORU) } else { Join-Path $PSScriptRoot 'output/yerel-deneme' }
$outputRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'output')).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
if (-not $denemeRoot.StartsWith($outputRoot, [StringComparison]::OrdinalIgnoreCase)) { throw 'Çalışma klasörü proje output dizini altında olmalıdır.' }
if (-not (Test-Path -LiteralPath $denemeRoot)) { New-Item -ItemType Directory -Path $denemeRoot | Out-Null }
# Davet bağlantıları ve sentetik personel şifreleri yalnız bu Windows kullanıcısına açık.
$denemeAcl = Get-Acl -LiteralPath $denemeRoot
$denemeIdentity = [System.Security.Principal.WindowsIdentity]::GetCurrent().User
$denemeRules = @($denemeAcl.Access)
$denemePrivate = $denemeAcl.AreAccessRulesProtected -and $denemeRules.Count -eq 1 -and
    $denemeRules[0].IdentityReference.Translate([System.Security.Principal.SecurityIdentifier]).Value -eq $denemeIdentity.Value -and
    $denemeRules[0].AccessControlType -eq 'Allow' -and
    $denemeRules[0].FileSystemRights -eq 'FullControl'
if (-not $denemePrivate) {
    $denemeAcl.SetAccessRuleProtection($true, $false)
    foreach ($denemeOldRule in @($denemeAcl.Access)) { $denemeAcl.RemoveAccessRuleSpecific($denemeOldRule) }
    $denemeRule = New-Object System.Security.AccessControl.FileSystemAccessRule($denemeIdentity, 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow')
    $denemeAcl.AddAccessRule($denemeRule)
    Set-Acl -LiteralPath $denemeRoot -AclObject $denemeAcl
}
$denemeLock = Join-Path $denemeRoot 'calisiyor.lock'
try {
    $denemeProbe = [System.IO.File]::Open($denemeLock, 'OpenOrCreate', 'ReadWrite', 'None')
    $denemeProbe.Dispose()
} catch [System.IO.IOException] {
    $girisAdresi = 'https://localhost:7298/Hesap/Giris'
    if (Test-Path -LiteralPath (Join-Path $denemeRoot 'BASLANGIC.html')) {
        Write-Host 'Uygulama zaten açık. Giriş sayfası açılıyor.'
        Start-Process -FilePath $girisAdresi
        return
    }
    throw 'İlk kurulum hâlen çalışıyor; mevcut başlatıcının tamamlanmasını bekleyin.'
}
Write-Host 'Yerel denemede antivirüs taraması etkin değildir. Yükleme örnek dosyalarla çalıştırılır.'
Write-Host 'Gerçek uygulama başlatılıyor. İlk kurulum biraz sürebilir; kayıtlar sonraki açılışta korunur.'
if ($TelefonTest) {
    dotnet run --project (Join-Path $PSScriptRoot 'Uygulama/CapYandal.Deneme') -- --yerel-deneme $PSScriptRoot --telefon-test
} elseif ($IncelemeSenaryolari) {
    dotnet run --project (Join-Path $PSScriptRoot 'Uygulama/CapYandal.Deneme') -- --yerel-deneme $PSScriptRoot --inceleme-senaryolari
} else {
    dotnet run --project (Join-Path $PSScriptRoot 'Uygulama/CapYandal.Deneme') -- --yerel-deneme $PSScriptRoot
}
if ($LASTEXITCODE -ne 0) { throw 'Başlatma tamamlanamadı. Yukarıdaki hata incelenmeli; kayıtlar otomatik silinmedi.' }
