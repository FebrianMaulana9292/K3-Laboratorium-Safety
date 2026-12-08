# Immersive K3 — Lab Safe VR (Unity 6)

Paket tambahan non-destruktif untuk project Unity 6.0.0.80. Paket ini dirancang untuk dipasang di atas project/scene laboratorium yang sudah ada.

## Prinsip penting

- Paket ini **tidak mengedit mesh, material, Transform, atau susunan objek room asli**.
- Semua objek permainan baru dibuat di bawah satu root bernama `ImmersiveK3_Additions`.
- Model APAR yang sudah ada di `Assets/fire_extinguisher (1).glb` digunakan sebagai dasar lima duplikasi. Setiap unit diberi nama, label kelas, dan penanda warna berbeda. Karena sumbernya hanya satu model, bentuk dasar kelima unit belum berbeda secara geometri. Jika model itu tidak terdeteksi, builder membuat bentuk APAR sederhana sebagai fallback.
- Prefab efek api/asap yang sudah ada di folder `Assets/Vefects/Free Fire VFX URP` akan digunakan jika tersedia. Jika tidak ditemukan, builder membuat efek partikel sederhana.
- Lima marker zona dapat digeser secara manual tanpa memindahkan meja atau benda asli.

## Cara memasang

1. Buka project Unity yang sama dengan project asal.
2. Pilih **Assets > Import Package > Custom Package...** lalu pilih `ImmersiveK3_Addon_Unity6000.unitypackage`.
3. Pastikan folder `ImmersiveK3LabSafeVR` ikut diimpor.
4. Buka scene yang berisi room laboratorium. Dari paket yang dikirim, scene laboratoriumnya berada di:
   `Assets/3D Laboratory Environment with Appratus/Scenes/Laboratory Scene.unity`
   Scene `Assets/Scenes/vr lobby ku tit.unity` adalah scene lobby/menu, bukan scene lab utama.
5. Pilih **Tools > Immersive K3 > Scene Setup Wizard**.
6. Klik **BUILD SETUP (TIDAK MENGUBAH ROOM)**.
7. Periksa root baru `ImmersiveK3_Additions` dan simpan scene.

## Objek yang dibuat

- `01_Fire_Zones_and_Anchors`: lima zona A, B, C, D, K. Builder mencoba mendeteksi permukaan meja/rak yang ada dan menaruh marker di atasnya.
- `02_APAR_Station_5_Types`: stasiun berisi APAR Air, Foam, CO2, Special Dry Powder (D), dan Wet Chemical (K).
- `K3_Desktop_Test_Rig`: kamera dan controller untuk mencoba game di MacBook.
- `XR Origin (nonaktif — aktifkan saat tes VR)`: rig XR contoh yang disiapkan nonaktif agar tidak bentrok dengan kamera desktop.
- `K3_HUD_Desktop` dan, jika prefab XR Origin ditemukan, `K3_HUD_VR`.
- Tanda EXIT tambahan, jika opsi tersebut dicentang.

## Pengaturan posisi zona

Builder memakai nama objek meja/rak untuk mendeteksi lima kandidat permukaan. Karena mesh dan nama objek dapat berbeda antar-scene, periksa posisi marker berikut di Scene View:

- `K3_ZoneAnchor_A`
- `K3_ZoneAnchor_B`
- `K3_ZoneAnchor_C`
- `K3_ZoneAnchor_D`
- `K3_ZoneAnchor_K`

Geser marker ke tengah permukaan meja yang sesuai. Objek hazard, collider target api, dan VFX mengikuti marker tersebut. Jika deteksi mengambil bounds rak/peralatan dan bukan permukaan meja, koreksi posisi marker secara manual. Jangan menggeser atau mengubah objek meja aslinya.

Stasiun APAR, rig pemain, dan tanda EXIT juga merupakan objek tambahan yang boleh dipindah untuk menyesuaikan tata letak room.

## Kontrol tes di MacBook

Klik Game View agar menerima input.

- `W A S D`: bergerak.
- Mouse: melihat / mengarahkan nozzle.
- `P`: mulai sesi; satu kelas kebakaran dipilih secara acak.
- `E`: ambil APAR yang sedang diarahkan kamera atau lepaskan APAR yang sedang dipegang.
- `Q`: tarik/lepas pin pengaman pada APAR yang sedang dipegang.
- Tahan klik kiri: semprotkan APAR.
- `X`: lakukan evakuasi.
- `Esc`: kunci/bebaskan mouse agar tombol HUD dapat diklik.

Gunakan tombol MULAI dan EVAKUASI pada HUD bila EventSystem dan UI input module aktif.

## Alur VR

Rig XR contoh dibuat nonaktif. Untuk mencoba mode XR:

1. Nonaktifkan `K3_Desktop_Test_Rig`.
2. Aktifkan `XR Origin (nonaktif — aktifkan saat tes VR)`.
3. Pastikan `XR Device Simulator` yang sudah ada di scene aktif untuk simulasi controller tanpa headset.
4. Grab APAR dengan interactor controller. Grab objek pin pada APAR untuk melepaskan pin. Gunakan aksi Activate/Trigger controller untuk mulai menyemprot, dan lepaskan trigger untuk berhenti.

Pemetaan aksi controller dapat disesuaikan dengan Input Actions yang digunakan project. Project asal sudah membawa aset XR Interaction Toolkit sample versi 3.0.11.

## Aturan skenario dalam prototipe

Untuk permainan, setiap kelas mempunyai satu agen pemadam yang ditetapkan sebagai jawaban benar:

| Kelas | Sumber simulasi | Agen yang ditetapkan di prototipe |
|---|---|---|
| A | Benda padat | Air |
| B | Cairan mudah terbakar | Foam |
| C | Peralatan listrik | CO2 |
| D | Logam mudah terbakar | Serbuk khusus kelas D |
| K | Minyak/lemak memasak | Wet Chemical |

Pemetaan ini adalah **aturan gameplay satu-lawan-satu untuk prototipe**, bukan tabel universal kompatibilitas APAR. Materi final perlu disesuaikan dan divalidasi oleh dosen/pembimbing K3 serta prosedur keselamatan yang berlaku. Simulasi ini bukan pengganti pelatihan atau prosedur darurat resmi.

## Jika ingin membatalkan tambahan

Hapus hanya GameObject `ImmersiveK3_Additions` dari Hierarchy. Room asli tidak menjadi child dari root tersebut, sehingga objek room tidak ikut terhapus. Folder `Assets/ImmersiveK3LabSafeVR/GeneratedMaterials` berisi material baru yang dibuat oleh builder; folder itu juga dapat dihapus bila tidak lagi dibutuhkan.

## Batas pengujian

Paket ini dibuat dari pemeriksaan isi `.unitypackage` dan kode sumber. Unity Editor tidak tersedia di lingkungan pembuatan paket ini, sehingga paket belum bisa dikompilasi atau diuji Play Mode di komputer ini. Setelah diimpor, periksa Console Unity. Jika muncul error compile, kirim screenshot Console agar bagian yang bermasalah bisa diperbaiki.
