# 第 1 步基线：SGW2A-MYD Staircase 考题

日期：2026-12-09

## 1. 考题的输入（我们拿到的原始图）

来源：`outsource\SGW\SHOP DRAWING\6.1 SGW-MYD Staircase-R03_260610-Ang\`

- `SGW-MYD Staircase-FULLSET-R03_260610-Ang.pdf`：15 页 A0，PELANTAR INSAN 出的 shop drawing（Rev 03，2026-06-10）。PDF 带矢量文字，可以直接读出轴号、尺寸和标高。
- 同名 `.dwg`（AutoCAD 原图）和 `.xlsx`。
- 图纸目录共 14 张：总平面 1 张、柱脚布置 1 张、Type 1/2 楼梯平台局部平面 3 张、剖面 ST1A–ST2D 4 张、典型节点详图 4 张，另加目录。
- 轴网：MYD-2 到 MYD-16 加 B-63，X 向 10900/7400 交替，总长 129100；Y 向 MYD-A/B/C/D/K/J，间距 5783/5783/5783/4227/1700。共 3 座 Type 1 楼梯、1 座 Type 2 楼梯。
- 后续改版：R02（2026-04-16）、R04、扶手 R00/R01/R03（另一套），以及 `6.4 SGW-MYD Staircase-comment`。

## 2. 考题的标准答案（你交给 TANRH 的成品）

Tekla 模型：`outsource\SGW2A\SGW2A-MYD STAIRCASE\`（Tekla 2025）

成品图纸：`FAB -MYD STAIRCASE - TANRH\`

| 类别 | 数量 |
|---|---|
| GA 图 | 6 DWG / 7 PDF |
| 构件图（Assembly） | 63 |
| 零件图（Part） | 144 |
| 清单 | 4 份（装配零件、螺栓、材料、零件） |
| NC 文件（.nc1） | 150 |
| CNC/DXF | 37 |
| 总重量（材料清单） | **40,824.0 kg** |

主要截面：UC254*254*89、UB356*254*91、UB356*171*45、UB203*102*23、UC152*152*30、C-250X90X9X13（S275），板件多为 S355。
另有 Addendum 1 R3（30 张构件图、50 张零件图），以及 `change.xlsx` 记录的编号变化。

## 3. 验收标准（草案，请你修改）

自动流程只拿第 1 部分的 R03 输入，产出要和第 2 部分对比：

1. **模型**：主构件（柱、梁、斜梁、平台梁）的数量、截面、材质和你的模型一致；端点坐标误差不超过 ±2 mm。
2. **重量**：总重和 40,824 kg 相差不超过 2%；每种截面的总长相差不超过 2%。
3. **节点**：柱脚、梁柱、斜梁节点的板厚、螺栓数和螺栓规格，与原图节点详图一致。
4. **出图**：GA、构件图、零件图、清单、NC、DXF 的数量和类型对得上；按 `1. To Client Format` 的目录结构输出；图框和样式用 TC-FIRM-TEMPLATE。
5. **人工把关**：模型核对和最终发图两处由你确认，其余步骤自动进行。

第一轮先做 Type 1 一座楼梯，通过后再做全套。

## 4. 现有 10 个 TSEP 工具的分级（只按 README 和验证记录判断）

| 工具 | 版本 | 文档里的验证证据 | 分级 |
|---|---|---|---|
| TC_AssemblyAutoViews | 1.1.0 | 在测试模型的真实图纸上跑通（WP.19、柱图 905 等） | 实机验证过 |
| TC_AutoDimension | 1.16.1 | 多轮 live apply / audit 记录 | 实机验证过 |
| TC_BraceOneFace | 1.8.0 | Tekla 2025 内插入组件并修改参数测试过 | 实机验证过 |
| TC_Profile_Comment | 1.2.0 | 有只读 live 检查，修过字段 bug | 部分验证 |
| TC_Selected_NC_DXF | 1.0.1 | 只有编译和打包，README 写着“尚未完成真实模型端到端验证” | 原型 |
| TC_GADrawingCreator | 1.0.0 | README 没有验证记录 | 待你确认 |
| TC_ConnectionDesign | 1.1.0 | README 没有验证记录（BS 5950 / SCI P212、P207） | 待你确认 |
| TC_ClashCheck | 1.0.0 | README 没有验证记录 | 待你确认 |
| TC_BarNesting | 1.1.0 | README 没有验证记录 | 待你确认 |
| TC_PlateNesting | 1.2.0 | README 没有验证记录 | 待你确认 |
| TeklaAutomationAI（图纸到模型） | 原型 | README 写着没跑过真实 AI 请求、AutoCAD COM 或 Tekla 建模 | 原型，第 2 步重做 |
| GABatch2025 | 0.1 | 原型，可能已被 TC_GADrawingCreator 替代 | 原型 |

“待你确认”的工具，你日常项目里如果已经在用，告诉我就改成“生产可用”。
