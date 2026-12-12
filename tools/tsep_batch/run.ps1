# Applies AutoViews then AutoDimension (TC defaults) to the given drawing marks, saving and closing each drawing.
param([Parameter(Mandatory)][string[]]$Marks)
$b = Join-Path $PSScriptRoot 'bin'
& "$b\av_batch.exe" @Marks; $av = $LASTEXITCODE
& "$b\ad_batch.exe" @Marks; $ad = $LASTEXITCODE
"AutoViews failures=$av  AutoDimension failures=$ad"
