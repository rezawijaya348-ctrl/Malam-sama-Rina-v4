# MALAM BERSAMA RINA V3
Game horror 3D first-person untuk Android — **MR. REZ STUDIO** — Unity 2022.3.62f1 (C#).

> **Status jujur:** seluruh proyek (kode, aset, pembangun scene, workflow) sudah disiapkan dan lolos pemeriksaan sintaks,
> tetapi **belum pernah dibuka di Unity Editor dan APK belum pernah dibangun**. Lihat `docs/STATUS.md`.

## Cara membuka dan membangun (jalur paling andal: lokal)
1. Pasang **Unity Hub** + **Unity 2022.3.62f1** dengan modul **Android Build Support** (termasuk OpenJDK, Android SDK & NDK Tools).
   Jika versi persis itu tidak tersedia, pakai 2022.3.x terbaru dan ubah `ProjectSettings/ProjectVersion.txt` serta `unityVersion` di workflow.
2. Unity Hub → *Add project from disk* → pilih folder ini. Tunggu impor selesai (pertama kali lama: Unity mengunduh glTFast & AI Navigation, lalu mengimpor `house.glb` 25 MB dan FBX Rina).
3. Menu **MR.REZ STUDIO → Build Everything**. Ini membuat otomatis: material & prefab kunci, Animator Rina, scene Intro/MainMenu/Game, NavMesh, pengaturan Android.
4. Menu **MR.REZ STUDIO → Run Validation** (pemeriksaan otomatis struktur scene, NavMesh, aset, inventory, lokalisasi). Baca `Builds/ValidationReport.txt`.
5. Buka scene `Assets/Scenes/Game.unity`, tekan Play untuk uji di Editor (WASD, mouse kanan = kamera, E = aksi, Shift = lari, C = jongkok, Space = lompat, F = senter, I = inventaris, Esc = jeda).
6. Menu **MR.REZ STUDIO → Build Android APK** → hasil di `Builds/Android/MalamBersamaRina_V3.apk`.

Jika langkah 3 berhenti dengan error, pesannya sengaja spesifik (mis. "Renderer 'Lantai' tidak ditemukan"). Kirimkan teks error itu.

## GitHub Actions
Workflow: `.github/workflows/build-android.yml` (memakai `game-ci/unity-builder@v4`, memanggil `BuildScript.CiBuild`).
Yang harus Anda siapkan di *Settings → Secrets and variables → Actions*:

| Secret | Keterangan |
|---|---|
| `UNITY_LICENSE` | Isi file lisensi `.ulf` (Unity **Personal**). |
| `UNITY_EMAIL`, `UNITY_PASSWORD` | Akun Unity (dipakai GameCI untuk aktivasi). |
| `UNITY_SERIAL` | Alternatif untuk lisensi **Plus/Pro** (menggantikan `UNITY_LICENSE`). |

Catatan penting: aktivasi lisensi **Personal** di CI sering bermasalah karena Unity mengubah mekanisme aktivasi manual (`.alf`).
Panduan resmi: https://game.ci/docs/github/activation . Jika sulit, bangun APK secara lokal (jalur di atas). APK **tidak** dianggap berhasil
sampai langkah "Periksa APK benar-benar ada" di workflow hijau.

## Struktur
- `Assets/Models`, `Assets/Animations/Rina`, `Assets/Resources/Audio`, `Assets/Art` — aset ASLI Anda (isi tidak diubah).
- `Assets/_Project/Scripts` — gameplay (Core, Player, World, AI, UI). `Assets/_Project/Editor` — pembangun scene/build/validasi.
- `Assets/Resources/Localization/strings.json` — semua teks Indonesia & English.
- `SourceAssets_NotImported/` — `laci3d.prisma` (proyek Prisma3D, tidak bisa diimpor Unity), `rumah horor separuh.gltf` (file kosong 101 byte), dan gambar referensi asli.
- `docs/ASSET_AUDIT.md` — hasil pemeriksaan semua aset. `docs/STATUS.md` — status tiap fitur.
