# RPF9 reader for the Xbox dump

[Vice Viewer VI](https://github.com/rpfexplorer/ViceViewerVI) by rpfexplorer (MIT, see `LICENSE`) reads the PS5's RPF9
archives. This copy reads **our Xbox Series dump** (`game_scarlett_master.exe` 1.0.2.1) instead, so the whole game opens:
198 archives, about 1.25 million files, with names. Changes by @edupode for Julia's Trainer Mod Loader:

- `src/Core/Eboot.cs` reads the PE exe instead of the PS5 eboot. The same white-box crypto is in it, elsewhere:
  key table at file offset `0x66E4700`, decrypt tables `0x6035D30`, encrypt tables `0x603FD30` (not yet checked on an
  encrypted entry), root IV `0x62FC270`. The Xbox root TOC key is `0x10000001` (the PS5's is `0x10000005`).
  No keys are copied here: they are read from your own exe when the tool starts.
- `src/Core/Rpf9.cs` also accepts root descriptor mode 4 (Xbox archives say 4, the PS5's 3; the decryption is the same).
- `src/Cli.cs` adds `--where <text>` (every file whose name has the text, in every archive at any depth) and
  `--pull <archive chain> --index <n> --out <file>` (one file, decrypted and decompressed).

## Use

Needs the .NET 8 SDK or newer. It reads your own dump and writes nothing into it. Never share what you extract: it is the
game's content.

```
cd src
dotnet build -c Release -o out
out\ViceViewerVI.exe --where player_story000_01_ --dump "<dump folder>" --eboot "<dump folder>\game_scarlett_master.exe"
out\ViceViewerVI.exe --pull packs.rpf/48 --index 213 --out head.bin --dump "<dump folder>" --eboot "<dump folder>\game_scarlett_master.exe"
```

The window (`out\ViceViewerVI.exe` alone) works too: pick the dump folder, then the exe as the "eboot".

## Character models (research notes, December 2026)

Jason is `player_story000_01` and Lucia `player_story000_00`. They are MetaPed characters: not one model but pieces, one
`.#dr` drawable each (head, eyes, hair, beard, every shirt, trousers and pair of boots), with `+hi` / `+lo` versions,
mostly in `packs.rpf/48`. A drawable (resource type 4) is, once decoded:

- after 16 zero bytes, zlib chunks: the first inflates to the virtual block (structures, pointers `0x5000_0000 + offset`),
  the second to the physical block (GPU data, pointers `0x6000_0000 + offset`)
- the virtual block holds the name (`player_story000_01_head_mr1_cau_000_m.#dr`), bounding boxes and the geometries;
  each geometry points at a vertex buffer and an index buffer in the physical block (element size 4, count, format 9 for
  vertices and 8 for indices)
- a 52-slot vertex declaration as in GTA V Enhanced: per slot, an offset into the vertex buffer (the data is stored one
  attribute after the other), a size and a DXGI-like format. The head's first geometry: 2958 vertices, 3362 triangles;
  position at `0x80` (8 bytes each), texture coordinates in slot 31 as plain `R32G32_FLOAT`
- **geometry: decoded** from the game's own mesh shaders (`MS_VS_Transform_PositionOnly` and the ped shader
  `MSNC_VS_PedTransformSkinD`, disassembled with VIctory's GFX10 decoder). `drawable/drdecode.py` turns a drawable
  into an OBJ with positions, normals and UVs; `drawable/objpng.py` draws an OBJ; `drawable/glb2obj.py` reads a
  glTF binary (a model to put in the game) the same way:
  - the virtual block has one record per buffer: u32 dwords, u16 4, u16 kind (9 vertices, 8 meshlet indices),
    u32 flags, u32 0, u64 `0x6000_0000` + offset in the physical block
  - index buffer: 12-byte header (u16 meshlet count; u32 triangle count; u32), then 16 bytes per meshlet (first
    dword: vertex count - 1 in bits 0-6, triangle count - 1 in bits 7-13, bit 14 = bit 16 of the vertex offset,
    bit 15 = bit 16 of the triangle offset; second dword: low 16 bits of the vertex offset, high 16 of the triangle
    offset), one dword per triangle (three 7-bit meshlet-local indices), one u16 per meshlet vertex
  - vertex buffer: 24 stream dwords (codec `d & 15`, stride `(d >> 3) & 60`, offset `(d >> 7) & 0x1fffffc`), offsets
    3 floats at `0x60`, axis mode at `0x6c`, scales 3 floats at `0x70`, UV scale at `0x7c`
  - stream 0, positions, 8 bytes: a = `lo >> 8`, b = `lo & 0xff | (hi & 0xffff) << 8`, c = `hi >> 16`, each
    `q * scale + offset`; x, y, z = (c, b, a) in mode 0, (b, c, a) in mode 1, (a, b, c) in mode 2
  - stream 2, normal and tangent, one dword: bit 31 set = octahedral normal in 10+10 bits plus a 10-bit tangent
    angle, clear = 8+8 bits plus a 7+7-bit octahedral tangent; bit 30 = bitangent sign
  - stream 3, UV: two snorm16 times the UV scale
  - streams 6 and 7, weights: 4 + 4 bytes, summing to 255; streams 8 and 9, bones: 4 + 4 u32 (low 12 bits, a
    bone number of the drawable) or bytes when the codec is 5
  - checked on Jason's head, t-shirt, jeans and boots: every triangle index in range, the stored normals agree with
    the surface (median dot 0.99 or more), UVs within 0..1, the pieces line up into one 1.84 m figure
- **not decoded yet**: the drawable's bone list (bone number -> skeleton bone) and the skeleton itself, then writing
  all of this back (an encoder) to put another model in a piece's place.

```
python -I drawable/drdecode.py head.bin 0xd70 head.obj      # head.bin: written by --pull; 0xd70: its virt size
python -I drawable/objpng.py head.obj head.png
```
