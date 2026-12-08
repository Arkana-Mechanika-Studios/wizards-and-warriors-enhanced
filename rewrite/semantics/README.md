# Semantics: field tables of the original's records

One table per record type of the original program (a character, a creature, an item in the world, a graphic object, a model, an
effect): what each byte range holds, in game terms. The C# types of `rewrite/src/WW.Core` and the readers of `rewrite/src/WW.Content` were
written from them; no code reads them at run time. `SemanticsTests` (`rewrite/tests/WW.Architecture.Tests`) checks them.

## Files
| File | Content |
|---|---|
| `records.csv` | `record,size,runtime_name,source,slice_use`: every record type here and its byte size |
| `<record>.csv` | the field table, one row per field, **tiling the record from offset 0 to its size without gap or overlap** |
| `<record>.flags.csv` | named bit values and enum values: `field,value,name,meaning,evidence` (values in hex) |
| `<record>.functions.csv` | `function,module,role,touches_fields,evidence`: the original functions that read or write the record |
| `<record>.notes.md` | a placeholder: the study notes behind the table are not published |
| `ratchet.txt` | the number of uncertain rows (confidence `low` or `unknown`); it may only go down |

## Field table columns
`offset,size,type,name,meaning,unit,readers_writers,persisted,confidence,evidence`
- `offset`, `size`: decimal bytes within the record. `type`: `u8 s8 u16 s16 u32 s32 f32 ptr bytes char[N] vec3 mat3 f32[N] s16[N] ...`.
  `ptr` is a 32-bit pointer in the original; `meaning` says what it points to.
- `name`: lower_snake_case game term. A range that is not understood is one row named `unknown_<hex offset>` with confidence `unknown`.
- `meaning`: one phrase in game terms. `unit`: `world units`, `ms`, `ticks`, `1/16 degree`... or `-`.
- `readers_writers`: original function names that read or write the field, `R:`/`W:` prefixed.
- `persisted`: `saved` (in a saved game), `file` (from a data file), `runtime` (derived at run time), `?`.
- `confidence`: `high` (a consuming function was found and the width and sign checked where it uses the field), `medium` (used
  consistently, width and sign not checked), `low` (a guess from one use), `unknown`.
- `evidence`: where the field was seen in the original program (a function).
