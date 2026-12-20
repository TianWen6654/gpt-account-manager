param([string]$OutputName='gpt账号管理.exe')
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $csc=Join-Path $fx 'csc.exe'
    Add-Type -AssemblyName System.Drawing
    $bitmap=[Drawing.Bitmap]::new(256,256)
    $graphics=[Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode='AntiAlias'
    $path=[Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddArc(4,4,116,116,180,90)
    $path.AddArc(136,4,116,116,270,90)
    $path.AddArc(136,136,116,116,0,90)
    $path.AddArc(4,136,116,116,90,90)
    $path.CloseFigure()
    $brush=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#08745E'))
    $graphics.FillPath($brush,$path)
    $pen=[Drawing.Pen]::new([Drawing.Color]::White,14)
    $pen.LineJoin='Round'
    $pen.StartCap='Round'
    $pen.EndCap='Round'
    $graphics.DrawPolygon($pen,[Drawing.Point[]]@('50,105','128,62','206,105','128,148'))
    $graphics.DrawLines($pen,[Drawing.Point[]]@('50,150','128,193','206,150'))
    $memory=[IO.MemoryStream]::new()
    $bitmap.Save($memory,[Drawing.Imaging.ImageFormat]::Png)
    $writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'src\Desk.ico')))
    try {
        $writer.Write([byte[]]@(0,0,1,0,1,0,0,0,0,0,1,0,32,0))
        $writer.Write([int]$memory.Length)
        $writer.Write([int]22)
        $writer.Write($memory.ToArray())
    } finally {
        $writer.Dispose()
        $memory.Dispose()
        $graphics.Dispose()
        $path.Dispose()
        $pen.Dispose()
        $brush.Dispose()
        $bitmap.Dispose()
    }
    $compilerArgs=@('/nologo','/target:winexe','/platform:anycpu','/codepage:65001','/optimize+',
        ("/out:"+$OutputName),'/resource:src\Style.xaml,Style.xaml','/win32icon:src\Desk.ico',
        '/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll',
        '/r:System.Web.Extensions.dll','/r:System.Xml.dll','/r:System.Xml.Linq.dll',
        "/r:$fx\System.Xaml.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll",
        "/r:$fx\WPF\WindowsBase.dll",'src\Profiles.cs','src\Usage.cs','src\Spaces.cs','src\SpacePicker.cs','src\Independent.cs','src\Main.cs')
    & $csc @compilerArgs
    if($LASTEXITCODE -ne 0){throw '编译错误'}
    Get-Item -LiteralPath $OutputName | Select-Object FullName,Length
} finally {
    Pop-Location
}
