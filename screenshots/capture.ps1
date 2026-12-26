Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$asm = [System.Reflection.Assembly]::LoadFrom("D:\CorrecteurFR-Jocelyn\Application\publish\win-x64\CorrecteurFR-Jocelyn.dll")
$app = New-Object CorrecteurFRJocelyn.App
$app.InitializeComponent()

function Save-ViewPng($window, $path, $w, $h) {
    $window.Width = $w
    $window.Height = $h
    $size = New-Object System.Windows.Size($w, $h)
    $window.Measure($size)
    $window.Arrange((New-Object System.Windows.Rect(0, 0, $w, $h)))
    $window.UpdateLayout()
    $rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap([int]$w, [int]$h, 96, 96, [System.Windows.Media.PixelFormats]::Pbgra32)
    $rtb.Render($window)
    $enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($rtb))
    $fs = [System.IO.File]::Open($path, [System.IO.FileMode]::Create)
    $enc.Save($fs)
    $fs.Close()
}

$ollama = New-Object CorrecteurFRJocelyn.Services.OllamaService
$settingsSvc = New-Object CorrecteurFRJocelyn.Services.SettingsService
$historySvc = New-Object CorrecteurFRJocelyn.Services.HistoryService
$applyTheme = [System.Action[CorrecteurFRJocelyn.Models.AppTheme]] { param($t) [CorrecteurFRJocelyn.App]::ApplyTheme($t) }
$confirm = [System.Func[string,bool]] { param($m) $false }
$openSettings = [System.Func[CorrecteurFRJocelyn.Models.AppSettings,CorrecteurFRJocelyn.Models.AppSettings]] { param($s) $null }
$openCompare = [System.Action[string,string]] { param($a,$b) }
$openHistory = [System.Action[CorrecteurFRJocelyn.Services.HistoryService,System.Action[CorrecteurFRJocelyn.Models.HistoryEntry]]] { param($h,$c) }
$copy = [System.Action[string]] { param($t) }

$vm = New-Object CorrecteurFRJocelyn.ViewModels.MainViewModel($ollama, $settingsSvc, $historySvc, $applyTheme, $confirm, $openSettings, $openCompare, $openHistory, $copy)
$vm.OriginalText = "Bonjour, nous avons recu votre documents`r`net nous allons faire le necessaire."
$vm.CorrectedText = "Bonjour, nous avons reçu vos documents`r`net nous allons faire le nécessaire."
$vm.StatusMessage = "Corriger terminé avec succès."
$vm.DurationText = "Durée : 0,68 s"

$win = New-Object CorrecteurFRJocelyn.Views.MainWindow($vm)
[CorrecteurFRJocelyn.App]::ApplyTheme([CorrecteurFRJocelyn.Models.AppTheme]::Clair)
Save-ViewPng $win "D:\CorrecteurFR-Jocelyn\Application\screenshots\theme-clair.png" 1260 780

[CorrecteurFRJocelyn.App]::ApplyTheme([CorrecteurFRJocelyn.Models.AppTheme]::Sombre)
Save-ViewPng $win "D:\CorrecteurFR-Jocelyn\Application\screenshots\theme-sombre.png" 1260 780

Write-Output "SCREENSHOTS_OK"
