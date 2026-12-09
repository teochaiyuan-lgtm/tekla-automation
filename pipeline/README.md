# pipeline

- `profiles.py`：把图纸上的截面写法换成 Tekla 截面名，并找出写错的截面
- `build.py`：intent + grid → 模型坐标的构件表
- `gen_macro.py`：构件表 → Tekla 2025 建模宏
- `compare.py`：构件表和标准答案（IFC 提取）比对

例：
```
python pipeline/build.py projects/SGW2A-MYD-Staircase/type1.intent.json projects/SGW2A-MYD-Staircase/grid.json projects/SGW2A-MYD-Staircase/out/type1.built.json
python pipeline/gen_macro.py projects/SGW2A-MYD-Staircase/out/type1.built.json --out projects/SGW2A-MYD-Staircase/out/TC_AUTO_SGW2A_T1_V1.cs --batch SGW2A-T1-V1 [--grid projects/SGW2A-MYD-Staircase/grid.json --levels "GF=14300,..."]
python pipeline/compare.py projects/SGW2A-MYD-Staircase/out/type1.built.json projects/SGW2A-MYD-Staircase/answer_key_main_members_V0.3.json --profiles UB356*254*91,UB203*102*23,UC254*254*89,UB356*171*45,UC152*152*23,UC152*152*37 --xrange 15000,105000
```
`tools/ifc_members.py` 需要 `pip install ifcopenshell numpy`。
