# 楼梯规则 v2 和工程决策记录（2026-12-09）

## 做了什么
`pipeline/stair_rules.py` 把楼梯的次构件做法写成规则，规则来自 TC 已完成的 SGW2A V0.3 模型：
- 梯梁 PC2：顶线和斜率由踏步的级高、级宽决定，并穿过上层平台的 TOG。梯梁中心线在 1200 宽踏步两侧外 47.5 mm。
- 平台搁栅 PC2：落在梯梁中心线上，从平台支承梁中心线起 93 mm。
- 平台封边 PC2：每个半边一根，长 1180 mm。
- L1 踏口角钢，L2 只在 Type 2 有梯梁转折短段。
- 悬挑平台下的 2L100 斜撑：按剖面 ST1B/ST2A/ST2B 加入。

规则以 Type 2 为基础写出，再用到 Type 1。两种楼梯有几个参数不同（见下），写成每座楼梯自己的 `rules` 覆盖值。

## 结果（和 TC 模型比，主构件，不含板件）

| 楼梯 | 主构件重量 | 精确匹配（≤ 5 mm） | ≤ 25 mm |
|---|---|---|---|
| Type 1 ×3 | 31.7 t | **80.1%** | **94.7%** |
| Type 2 | 8.0 t | **85.5%** | **94.8%** |

Type 2 的盲考结果是 48.6%。v2 已经不是盲考：规则是从答案里学出来的，下一个项目才能检验这些规则能不能通用。

## 工程决策（资深钢结构工程师角色）
| # | 问题 | 决定 | 理由 |
|---|---|---|---|
| D1 | 构件表 B2 = "UC 245x254x89"，不存在这个截面 | 按 UC254x254x89 | 这是唯一接近的 BS4 截面，重量 89 kg/m 也对得上，TC 原模型也用它 |
| D2 | Type 2 柱线上 +18.960 的梁，ST2C/ST2D 标 B2，TC 模型用 B3 | 跟 TC 模型用 B3（UB356x171x45），列为待确认 | 同一层前后两排平台边梁都是 B3；B2（UC254）在这一层没有别的用处，标注更像是笔误。需要工程师书面确认 |
| D3 | Type 2 顶层 B1：构件表写 UC152x152x23，TC 模型用 UC152x152x30 | **按图纸 UC152x152x23**，列为待确认 | 图纸没有 x30 这个截面，模型改用 x30 的依据找不到。如果是 RFI 回复的结果，请提供 RFI 编号 |
| D4 | 悬挑平台长度：L3 写 1226*，L4 写 1370*（星号表示 Pending RFI） | 按图纸尺寸建 | TC 模型里 L4 是 1431，可能已有 RFI 回复，需要确认后更新 |
| D5 | Type 1 与 Type 2 的规则参数不同（梯梁顶线离平台边 33 / 335、搁栅伸出 102 / 401、封边 110 / 191、踏口角钢位置在"离开"或"到达"的半边、只有 Type 2 有转折短段） | 每座楼梯单独设参数 | 两种楼梯对"平台边"的定义方式不同（级宽 300 和 275，转折做法也不同）。要等更多项目才能合并成一套通用规则 |
| D6 | 踏口角钢截面名：Type 1 用 L100*100*10，Type 2 用 L100x10 | 各自沿用 TC 模型的写法 | 实际是同一种角钢，只是名字写法不同。建议统一成 L100*100*10 |

## 可行性检查
- 柱 UB356x254x91 是 TC 的自定义截面（h 352.8，b 253.9，tw 9.52，tf 16.3），不是 BS4 截面。新模型必须带 SGW2A 的 profdb.bin。
- Type 2 平台 L4 后边的 PC2 在柱排外 73 mm，和 C1 翼缘（宽 254，单侧 127）会重叠约 54 mm。TC 模型也是这样建的，节点处要切角或加垫板。第 3 步做节点时处理。
- 还没做：踏步、L75x6 格栅角码、PLT10x70 挡板、柱脚板、所有螺栓和节点。这些都是第 3 步的内容。

## Engineer rulings 2026-12-09 (senior engineer thread; tracker tab 工程决策)
- D1: UC254x254x89. Closed, not a major change.
- D2: **Changed. Follow the drawing.** The two 5767 beams along Y at +18.960 on Type 2 are B2 (UC254x254x89), not B3. The section depth scales to about 257 mm, and the landing 2/3 plan labels them B2. B3 would have about 37% less Wpl (775 vs 1224 cm3), and there is no RFI on record. In the benchmark this counts as a known TC deviation and is excluded from the score. Sent to teo as a major decision. If teo shows a client approval for B3, revert. `type2.v2.intent.json` has been updated.
- D3: Keep the drawing's B1 = UC152x152x23 S355. There is no x30 in the R02/R03 lists. Known TC deviation, excluded from the score.
- D7 (new): The Type 1 B1 from TC Addendum 1 (889 mm) is S275 in the TC model, but the drawing says S355. Follow the drawing (the intent already uses S355). Excluded from the score.
- D4: RFI open. Build per drawing (1226/1370), flag the members HOLD (no drawing release), and score them as "RFI open".
- D6: Normalise every nosing angle to L100*100*10 (the catalog alias is in `profiles.py`).
- Pending: R04 DWG (6.2 folder, 2026-07-27, no PDF). If R04 changes B2 to B3 or x23 to x30, the rulings are reversed.

## Engineer rulings after v3 QC (DWG reference object R03 + R04 extract), 2026-12-09
- D2 **reversed**: keep B3 UB356x171x45 at Type 2 +18.960. R04 relabels it B3 + B4, which matches the TC model, and the latest revision wins (rule R5). Counts as a match. teo has been told separately, because R04 is named 26XXXX and may be an unissued draft.
- D3 stands (R04 also has UC152x23). D4 unchanged (HOLD, RFI open).
- M1 **change**: Type 2 columns get their depth along Y (`web: "Y"`). This follows the R03 base plate 295(X) x 395(Y) and the TC IFC anchor bolt pitch X126/Y155. The IFC member check does not test orientation; TODO: add an orientation check from the anchor bolt / base plate pattern.
- M2 **change**: ST1-*-021 is B1a UC152x152x37 S355 (ST1D Landing 5). The TC model has UC152x23 S275, which counts as a known TC deviation. This supersedes D7, and the change goes to teo as major.
- M3: keep C2 at Y 9263 (TC). The DWG views contradict each other; logged only. M4: keep (rule R7: dimension text governs, and ≤3 mm geometry differences are not mismatches). M5: duplicate DWG line, one member.
- Ground stringers (members 36/37 on both types): CutPlane at SFL +14.300 (`cut_below_level`). No steel below the slab; base plates come in step 3.
- Macro: `out/TC_AUTO_SGW2A_ALL_V4.cs`, batch SGW2A-ALL-V4.
- Update: teo confirmed that R04 is the officially issued revision, so D2 = B3 and M2 = B1a are final. **D4 final**: the RFI reply matches the drawing, so L3 = 1226 and L4 = 1370 are built as drawn and the HOLD is released. In QC round 2, check whether TC's ~1431 is just a different measuring basis before scoring it as a deviation.

## QC round 2 rulings (R04), v5, 2026-12-09
- P1: keep 1437. The 1500 is a CL-to-CL setting-out dimension (rule R10: compare setting-out points, not part lengths).
- P2/G1: the R04 tread nosings lie on the Tekla stringer top line + constant within ±2 mm, and the risers are equal. So we keep the stringer end points; R04's stringer end set-out is the only thing that differs.
- P3: R04 governs. The Type 1 L1 nosing angle sits 150 from C2 CL, so `nosing_angle_from_edge_into_flight` goes 187→200. The The 165 runs to the grating edge line, not to steel, and L3 reads 159, so the trimmer **stays at 110** (outer face at C2+155, as TC has it). New rule: only dimensions that reference steel drive steel positions; grating and finish lines don't. (v5 had 120; v6 reverts it.)
- P4: R04 governs on both types. Clear 1200 between stringer channels and an 80 gap between flights mean the channel inner face sits on the tread edge, so `stringer_offset_from_tread_edge` goes 47.5→45. Geometry only: Type 1 stringers still sit about 5.4 mm off R04 in absolute Y (Type 2 about 1 mm). The flight group is already centred between the C1 lines (centre 3302.5 local), so re-centring doesn't remove the offset; logged as geometry-only.
- G2: no detail dimensions the L1 landing angle height, so we keep +14 and log it. R04's only grating-angle note calls out L75x75x6.
- TOS 23.668 is a typo; 23.660 governs (R9). D4: TC's 1431 is a TC error of about +61; we keep 1370.
- Macro: `out/TC_AUTO_SGW2A_ALL_V6.cs` (v5 with the trimmer reverted).
- v6/v7: the front L1 angles at Type 1 L2/L4 follow R04's drawn geometry. The angle centre sits at edge+150 (`nosing_angle_from_edge_into_flight` per-landing override), because R04's toe is 200 past the flight line at L2/L4 and 150 at L1/L3; this is a systematic arriving-vs-departing difference. This needs a clash check against the stringers and the first/last treads, and falls back to symmetric if anything clashes. The Type 1 stringer group being 5.4 mm off in Y is geometry-only and closed.
- Team practice from 2026-12-09: mismatches of 10 mm or less, or with no steel-referenced dimension, are logged only. Rulings are batched; changed parts are modified in place instead of rebuilding all 299.
