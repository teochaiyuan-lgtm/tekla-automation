# tekla-automation

TC Steel：从 AutoCAD shop drawing 自动建 Tekla Structures 2025 模型，并出全套制造图纸。

## 计划（2026-12-09 确认）

1. **建立考题和基线**：用 SGW2A-MYD Staircase 当考题，输入 R03 shop drawing，产出要和已交付 TANRH 的成品比对。见 [docs/01-baseline-SGW2A-MYD-Staircase.md](docs/01-baseline-SGW2A-MYD-Staircase.md)。
2. **图纸到模型**：Claude 读 DWG/PDF，提取轴网、标高、构件和截面，人工核对后生成 Tekla 建模宏，在用户电脑上运行，再和原模型比对。
3. **节点和出图串联**：节点用 Tekla 组件，验算用 TC_ConnectionDesign；编号后批量跑 GA、构件图视图、标注、报表、NC/DXF，按 `1. To Client Format` 输出。
4. **多 agent 团队**：读图、建模、节点、出图、QA 五个 agent，加一个主管。人工只在模型核对和最终发图两处把关。

## 目录

- `docs/`：计划、基线、验收记录
- 代码目录在第 2 步开始后加入
