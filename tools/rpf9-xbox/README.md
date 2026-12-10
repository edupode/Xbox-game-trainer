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
- **not decoded yet**: positions and indices are compressed. The vertex buffer starts with a descriptor per stream (a
  codec byte and an offset), the bounding box and dequantisation scales; the index buffer starts with a cluster header
  (28 clusters, triangle count). Replacing a model needs this codec, both ways.
