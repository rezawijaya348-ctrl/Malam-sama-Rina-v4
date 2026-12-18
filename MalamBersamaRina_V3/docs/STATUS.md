# Status Fitur (per 19 Des 2026)

Legenda: **K** = sudah dikodekan · **V** = diverifikasi otomatis oleh `Validation` saat build (belum pernah dijalankan) · **?** = belum diuji di Unity/perangkat.

Pemeriksaan yang SUDAH dilakukan di lingkungan pembuatan: analisis struktur semua GLB/FBX, validasi algoritma pengelompokan laci terhadap data GLB (27 laci × 5 bagian), pemeriksaan sintaks C# (tidak ada error sintaks).
**Belum dilakukan:** membuka proyek di Unity, menjalankan game, membangun APK. Tidak ada klaim "berfungsi" untuk fitur di bawah sebelum Anda/CI menjalankannya.

| Fitur | Status |
|---|---|
| Rumah asli house.glb + collider | K, ? |
| Spawn dekat pintu utama + Safe Zone (NavMesh Not Walkable + cek posisi) | K, V (spawn di zona & NavMesh), ? |
| 27 laci asli, buka/tutup, kunci tampil, "Laci kosong" | K, V (jumlah laci), ? (arah luncur & tampilan visual belum dilihat) |
| Kunci acak: 4 warna, 4 laci berbeda, terjangkau NavMesh | K, V (keterjangkauan), ? |
| Inventory (4 slot, ikon, warna, nama, status, info) terhubung gameplay | K, V (logika), ? (UI) |
| 4 gembok berwarna, "BUKA GEMBOK/UNLOCK PADLOCK", kunci salah tidak terpakai, gembok hilang | K, V (4 warna unik), ? |
| Pintu utama terbuka setelah 4 gembok, pembatas dinonaktifkan | K, ? |
| 3 nyawa, respawn di Safe Zone, guard anti-ganda | K, ? |
| Kunci jatuh saat mati, tetap ada di dunia, bisa diambil lagi | K, V (logika status), ? |
| AI Rina 7 state + NavMeshAgent | K, V (Rina di NavMesh), ? |
| Animasi Rina | K; **6 dari 8 klip memakai fallback** (lihat ASSET_AUDIT) |
| BLACK ENDING (Retry / Main Menu) | K, ? |
| HAPPY ENDING + animasi Angry | K, ? |
| Jalan/lari/jongkok/lompat/kamera/senter/sembunyi (lemari) | K, ? |
| Kontrol sentuh Android responsif (safe area) | K, ? |
| Dua bahasa, tersimpan, semua teks dari strings.json | K, V (kunci lengkap, pindah bahasa) |
| Audio asli | K, V (file ada), ? |
| Menu/ikon sesuai referensi | K (latar, logo, ikon, intro), ? |
| URP | **Tidak dipakai**: Built-in Render Pipeline dipilih karena konversi material glTFast→URP tidak bisa saya uji tanpa Unity. Bisa dimigrasi nanti. |
| Unity Localization package | **Tidak dipakai**: diganti sistem JSON terstruktur sendiri (tabel Unity Localization perlu dibuat di Editor). |
| LOD / Occlusion Culling | Belum. Optimasi yang ada: tanpa bayangan realtime, ASTC, audio Vorbis/streaming, ARM64 IL2CPP. |
| Build APK | **Belum dibangun.** |

## Risiko yang paling mungkin muncul saat pertama dijalankan
1. Versi Unity / paket (glTFast 6.9.1, AI Navigation 1.1.5) tidak ter-resolve → sesuaikan di `Packages/manifest.json`.
2. Laci meluncur menembus panel depan lemari (panel setinggi penuh ada di kedua ujung) → arah/jarak bisa disetel di `GameSceneBuilder`.
3. Pengaturan NavMesh agent (radius 0,28) gagal tertulis → pintu 0,9 m tidak terhubung; `Validation` akan melaporkan laci tidak terjangkau.
4. Rina terlalu kecil/besar (`RinaTargetHeight = 1.45` m, asli ±1,0) atau tekstur tidak muncul.
5. Memori/performa HP kelas bawah: rumah 25 MB, 24 tekstur JPEG, 292 mesh tanpa LOD.
6. Arah depan model lemari saat bersembunyi, posisi kamera di dalam lemari.
