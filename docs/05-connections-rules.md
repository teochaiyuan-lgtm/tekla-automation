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
