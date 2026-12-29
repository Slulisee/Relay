param([string]$Folder)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$ico=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $Folder 'Relay.ico')))
try{
    $sizes=16,24,32,48,64,128,256
    $ico.Write([uint16]0);$ico.Write([uint16]1);$ico.Write([uint16]$sizes.Count)
    $offset=6+16*$sizes.Count
    $images=[Collections.Generic.List[byte[]]]::new()
    foreach($size in $sizes){
        $img=[Drawing.Bitmap]::new(256,256);$g=[Drawing.Graphics]::FromImage($img)
        $g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.Clear([Drawing.Color]::FromArgb(30,30,28))
        $pen=[Drawing.Pen]::new([Drawing.Color]::FromArgb(255,97,46),35)
        $pen.StartCap=$pen.EndCap=[Drawing.Drawing2D.LineCap]::Flat
        $heights=42,73,42
        for($i=0;$i -lt 3;$i++){$g.DrawLine($pen,(74+$i*54-$heights[$i]*.33),(128+$heights[$i]),(74+$i*54+$heights[$i]*.33),(128-$heights[$i]))}
        $small=[Drawing.Bitmap]::new($img,$size,$size)
        $mem=[IO.MemoryStream]::new();$small.Save($mem,[Drawing.Imaging.ImageFormat]::Png)
        $bytes=$mem.ToArray();$images.Add($bytes)
        $ico.Write([byte]($size%256));$ico.Write([byte]($size%256));$ico.Write([uint16]0)
        $ico.Write([uint16]1);$ico.Write([uint16]32);$ico.Write([uint32]$bytes.Length);$ico.Write([uint32]$offset);$offset+=$bytes.Length
        $mem.Dispose();$small.Dispose();$pen.Dispose();$g.Dispose();$img.Dispose()
    }
    foreach($image in $images){$ico.Write($image)}
}finally{$ico.Dispose()}
