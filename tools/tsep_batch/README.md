# TSEP batch runner (AutoViews + AutoDimension)

This runs TC's AssemblyAutoViews and AutoDimension TSEP tools without their UI, on assembly drawings chosen by mark.

- `src/`: copies of the TSEP sources (App.cs + Core.cs) from `TC Steel-Tekla Firm Folder\6. R&D\Codex`. The originals are not modified.
- `AvBatch.cs`: opens each drawing (`DrawingHandler.SetActiveDrawing`), runs `Engine.Analyze(new Settings())` + `Apply` with the TC defaults, then saves and closes it.
- `AdBatch.cs`: `DrawingBatchRunner.Run(..., Options.Reference(0), ...)`, the same batch path as the AutoDimension UI. It saves and closes each drawing.
- **Build:** `powershell -File build.ps1` (csc 4.0, Tekla 2025 bin).
- **Run:** `bin\av_batch.exe [C1.7] [PC2.23]` and then `bin\ad_batch.exe [C1.7] [PC2.23]`, or `run.ps1 -Marks "[C1.7]","[PC2.23]"`.
- **Model guard:** the model path must contain `\_TC_AUTO_RUNS\`. Override it with the env `TSEP_MODEL_GUARD`.
