# Step 3 connection rules (Tekla 2025, verified on the TEST model)

## Column base plate: Base plate (1004)
- Primary object: the column, modelled bottom→top (start point at SFL).
- Reference point: the column start point.
- **Detail type: END** (End detail). An intermediate detail turns the whole anchor assembly upside down: the plate goes under SFL, the column is extended through it, and the anchor rods point up. A j1004 attribute file **cannot** carry the detail type (`detail_type=1` in the file is ignored), so insert code and anyone placing it by hand must set End detail explicitly.
- Up vector 0,0,0: Tekla resolves it to the column's own direction, which works for both web-X and FRONT columns.
- Position: middle plane. Attributes: `TC_SGW2A_BP_C1` (PLT20×295×395 S355, 4-M24 at 155×125, edges 120/85, per R04 8511).
- Verified result: plate at Z 0..20, column fitted to start at +20, rods from −430 to +70, nuts and washers on top.

## Materials (R04 notes 1–2)
- Every plate a component generates is S355 (not the S275 default). After every insert, QA lists plates below S355 and expects 0.
- Bolts are 8.8 hot-dip galvanized. The catalog has no 8.8 HDG entry, so 8.8XOX is used for now (open item: add a catalog entry).

## C2 columns
- C2 sits on B2 (12 mm plate, 4-M20 8.8) and has no foundation base plate. Attribute file: `TC_SGW2A_BP_C2` (to do).

## Engineer rulings on the warning batch (2026-12-09)
- B3 → C1 web: Shear plate (146), fin plate 10×100×290, 4-M20 at 70. Bolts ≥40 from the free edge and from the B3 end. No cope (74.5 mm flange clearance).
- PC2 → C1/C2 end plates: 280 high, 3 rows at 60, per R04 7a–9a.
- Landing channel → inclined stringer: use the R04 detail if one exists. Otherwise a shop-welded fin plate on the stringer web, square to the channel, with 2-M20 to the channel web. The channel stays square-cut; no skewed or bent end plate.
- C2 heads: never use a plate wider than the supporting flange, and don't use the 5.4 mm C2 web for bearing. B1a→C2 gets a 12 mm cap plate under B1a with 4-M16. B2→C2 is a bearing type (cap or base plate).
- Stringer feet: 25 mm grout, PLT15 underside at SFL+25 (top +40). The stringer cut is at SFL+40 (`cut_below_level` 14340).
- Tread cleats: PL6×75×200 S355, 2 per tread, 2 slots Ø14×35 (bolts by others), shop-welded to PC2.
