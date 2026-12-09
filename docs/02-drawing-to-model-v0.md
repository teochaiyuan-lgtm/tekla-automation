# 第 2 步 v0：图纸转模型（Type 1 主框架）

日期：2026-12-09

## 流程

```
R03 shop drawing (PDF/DWG)
   │  Claude 读图（读图 agent）
   ▼
projects/<项目>/type1.intent.json   ← 构件按轴线和标高描述，每根都写明出处（basis）
projects/<项目>/grid.json           ← 轴网
   │  pipeline/build.py（固定规则，不靠 AI）
   ▼
out/type1.built.json                ← 模型坐标、参考线、中心线，以及待确认问题 issues
   │  pipeline/gen_macro.py
   ▼
out/TC_AUTO_SGW2A_T1_V0.cs          ← Tekla 2025 建模宏
   │  pipeline/compare.py（和标准答案比对）
   ▼
out/type1.compare.json
```

标准答案从你的模型 IFC（`SGW2A-MYD STAIRCASE-V0.3.ifc`）用 `tools/ifc_members.py` 提取，共 485 根主构件。

## v0 结果（3 座 Type 1：MYD-4、MYD-8、MYD-12）

范围：柱 C1/C2、梁 B1/B2/B3。这部分占 Type 1 构件重量的 68%（21.6 t / 31.7 t，不含板件）。

| 项目 | 结果 |
|---|---|
| 生成构件 | 63 |
| 答案里同截面的构件 | 66 |
| 匹配（截面相同，中心线偏差 ≤ 5 mm） | **63** |
| 最大位置偏差 | 3.0 mm（C2 位置：图纸 3445，模型 3442） |
| 多建 | 0 |
| 漏建 | 3：你在 landing 3 把 C2 断成两段，v0 只建了一根通长 |

端部长度差不计入失败，因为节点会切短构件。B2 两端比柱中心线各短约 190 mm。

## 读图时发现的问题（自动写入 issues）

1. 构件表把 B2 写成 `UC 245x254x89`，没有这个截面，按 UC254*254*89 处理。你的模型用的也是 UC254*254*89。
2. ST1D 顶部把这根标成 B1a（UC152x152x37），构件表里的 B1 是 UC152x152x23。你的模型用的是 UC152*152*23。

## 需要说清楚的限制

- v0 的 intent 文件是我先看过答案 IFC 之后才写的，所以不算盲考。下一轮用 Type 2 楼梯做盲考：先写 intent，再打开答案。
- 宏还没编译过。这台云端机器上没有 Tekla API DLL，要在你的电脑上编译和运行。
- 柱的转角（FRONT/TOP 对应翼缘朝向）要在第一次运行时确认。
- 还没做的部分：梯梁 PC2（C-250）、平台次梁、L1 角钢、踏步角钢 L75x6、板件、节点。v1 做这些。

## Tekla 实机运行 v0（2026-12-09，在 teo 电脑上的空模型 TC_AUTO_TEST_SGW2A_T1_V0 里）

- 编译：通过，0 错误、0 警告。
- 截面库：空模型里没有 `UB356*254*91`。这是 SGW2A 模型里的自定义截面（h 352.8，b 253.9，tw 9.52，tf 16.3）。把原模型的 profdb.bin 复制到测试模型后可以找到。原模型只读，没有改动。
- 插入：63 根全部插入。读回的截面、材质、坐标和宏里的数据一致，误差在 0.01 mm 以内。
- 重复运行：会被拦下，构件数量保持 63 根不变。
- **转角全部错了**：柱用 FRONT 时腹板沿 Y 方向，用 TOP 时沿 X 方向；梁用 FRONT 会侧躺。已修正：柱腹板沿 X 用 TOP，沿 Y 用 FRONT；梁一律用 TOP。Depth BEHIND 让参考线落在钢梁顶面，这一点正确。
- 修正后的宏是 `out/TC_AUTO_SGW2A_T1_V1.cs`，批次号 SGW2A-T1-V1。
