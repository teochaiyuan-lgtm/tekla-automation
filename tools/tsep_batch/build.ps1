# Builds av_batch.exe and ad_batch.exe from copies of the TSEP sources (src\) plus the batch entry points.
$ErrorActionPreference = 'Stop'; Set-Location $PSScriptRoot
$bin = 'C:\Program Files\Tekla Structures\2025.0\bin'; $csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$refs = @('Tekla.Structures.dll','Tekla.Structures.Model.dll','Tekla.Structures.Drawing.dll','Tekla.Macros.Runtime.dll') | ForEach-Object { '/reference:' + (Join-Path $bin $_) }
New-Item -ItemType Directory -Force bin | Out-Null
& $csc /nologo /target:exe /platform:x64 /out:bin\av_batch.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll @refs src\AutoViews\App.cs src\AutoViews\Core.cs AvBatch.cs
if ($LASTEXITCODE -ne 0) { throw 'av_batch build failed' }
& $csc /nologo /target:exe /platform:x64 /out:bin\ad_batch.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll @refs src\AutoDimension\App.cs src\AutoDimension\Core.cs AdBatch.cs
if ($LASTEXITCODE -ne 0) { throw 'ad_batch build failed' }
