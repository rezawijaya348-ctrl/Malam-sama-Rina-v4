# Audit Aset (dilakukan sebelum integrasi)

| Aset | Hasil pemeriksaan | Tindakan |
|---|---|---|
| `house.glb` (25 MB) | GLB valid & utuh (panjang header = ukuran file). 294 node, 292 mesh, 65 material, 24 tekstur JPEG. Pintu utama = `Model 12`; empat gembok = `Model`, `Model 2`, `Model 3`, `Model 4` (material `PadlockBody1/…`, warna: biru, kuning, ungu, merah). | Dipakai apa adanya. Objek dicari lewat material/geometri. |
| Laci | Tidak ada node bernama "laci". Ditemukan **9 unit lemari kecil × 3 laci = 27 laci asli**, masing-masing 5 bagian mesh "Kubus" (4 dinding + 1 dasar). Divalidasi terhadap data GLB: 27 laci × 5 bagian. | `GameSceneBuilder` menggabungkan 5 bagian jadi satu objek laci yang bisa meluncur. **Tidak ada laci baru dibuat.** |
| `rina.glb` (14 MB) | Mesh statis **tanpa skin/rangka** (77.324 vertex). Tidak bisa dianimasikan sendiri. | Material & tekstur aslinya dipakai pada model ter-rig. |
| `Strut Walking / Angry / Defeated.fbx` | Ekspor Mixamo "With Skin": 66 tulang, mesh `geometry_0` dengan **77.324 vertex = sama persis dengan rina.glb**. Jadi Rina sudah ter-rig. Durasi: 1,43 s / 19,17 s / 6,73 s. | FBX dipakai sebagai model Rina (Humanoid). Tidak ada T-pose. |
| `laci3d.prisma` | Arsip proyek Prisma3D (bukan format Unity/glTF). | Disimpan di `SourceAssets_NotImported`. |
| `rumah horor separuh.gltf` | 101 byte, scene kosong. | Diabaikan. |
| `kunci.glb`, `gembok.glb`, `door.glb`, `exit_door.glb`, `lemari.glb`, `senter.glb`, `baterai.glb`, `catatan_kode.glb` | Valid. Kunci putih (diwarnai per warna). | `kunci`, `lemari`, `senter` dipakai. `gembok`/`door`/`exit_door` **tidak dipakai** karena `house.glb` sudah memuat pintu + 4 gembok berwarna (sesuai spesifikasi "pintu yang sudah mempunyai empat gembok"). `baterai`, `catatan_kode` belum dipakai (tidak diminta). |
| Audio (12 file) | Semua dipakai dengan nama file asli. | — |
| `cover.png`, `menu_reference.jpg`, `developer_intro.jpg` | Dipakai: cover → ikon aplikasi; intro → splash; menu_reference → latar menu (teks yang tertanam dihapus agar tombol bisa dua bahasa) + logo diekstrak dari cover. | — |

## KEKURANGAN ASET (perlu keputusan/aset dari Anda)
**Animasi Rina yang diminta tetapi belum ada:** Idle, Running, Searching, Looking Around, Catching, Eating.
Hanya ada Walking, Angry, Defeated. Sementara dipakai fallback:
- Idle = pose dari klip jalan dibekukan; Running = klip jalan dipercepat 2,4×;
- Searching/Looking Around = pose diam + kepala diputar lewat kode; Catching = klip Angry; Eating = klip Defeated.

Untuk menggantinya: unduh dari Mixamo untuk karakter yang sama ("With Skin", FBX) dengan nama **Idle.fbx, Running.fbx, Searching.fbx (atau Looking Around.fbx), Catching.fbx, Eating.fbx**,
taruh di `Assets/Animations/Rina/`, lalu jalankan *Build Everything*. Controller otomatis memakainya.

**Audio khusus yang belum ada:** buka laci, buka gembok, musik/ SFX ending. Fallback: `sfx_door` (pitch diubah) untuk laci, `sfx_beep` untuk gembok, `sfx_jumpscare`+`sfx_heartbeat` untuk Black Ending, `Rina menjerit` untuk Happy Ending.

**Pertanyaan:** untuk apa `Defeated.fbx` dimaksudkan? Pemain first-person tidak punya tubuh, jadi "animasi kalah" saat ini berupa kamera menoleh ke Rina lalu ambruk; `Defeated` dipakai sebagai fallback "Eating".
