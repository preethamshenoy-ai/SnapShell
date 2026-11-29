# SnapShelf — Microsoft Store Submission & Yield Playbook

**Publisher Display Name:** Preetam Shenoy  
**Pricing Model:** Free Core + `$2.99` Lifetime Pro Durable Add-on (`Windows.Services.Store.StoreContext`)

---

## 1. Partner Center & Tax Setup Checklist

1. **Individual Developer Account (`$0` registration):**
   - Sign in at `storedeveloper.microsoft.com` using your personal Microsoft Account (MSA) and complete government ID + selfie verification.
   - Verify **Publisher Display Name** is set to `Preetam Shenoy`.
2. **Payout & IRS Form W-8BEN (India–US DTAA):**
   - In Partner Center **Payout and Tax Profile**, submit **Form W-8BEN** with your Indian **PAN** as Foreign Tax ID (FTIN) to claim India–US DTAA treaty withholding reduction instead of the default 30% US withholding.
3. **Reserved App & Durable Pro Add-on (Configured):**
   - **Reserved App Name:** `SnapShelf: Action Shelf & File Engine` (`Store ID: 9NZLWXRQ8WMB`)
   - **Package Identity Name:** `PreetamShenoy.SnapShelfActionShelfFileEngine`
   - **Publisher CN:** `CN=9EB9AD0D-A7E1-41FE-9350-58CBA5BDD1DC`
   - **Package Family Name:** `PreetamShenoy.SnapShelfActionShelfFileEngine_2rp36cd9831vm`
   - **Durable Add-on:** `SnapShelfPro` (`Store ID: 9MWKBQ8GPK5B`, priced at USD `$2.99` worldwide)
   - Both `ProLicenseService.cs` and `Package.appxmanifest` are already updated with these exact Partner Center IDs. Remember to complete the remaining Add-on submission fields (Description, 300x300 PNG icon, Properties, Age rating) and publish the parent app first before submitting `SnapShelfPro`.
4. **Build Signed-by-Store Release MSIX:**
   ```powershell
   dotnet publish src/SnapShelf.App/SnapShelf.App.csproj -c Release -p:Platform=x64 -p:GenerateAppxPackageOnBuild=true --no-restore
   ```
   Upload the generated `.msix` / `.msixupload` to Partner Center — Microsoft automatically code-signs it for free upon certification.

---

## 2. Privacy Declaration (Store Certification)

- **Data Collected:** None. All PDF merging/compression, image conversion, EXIF/GPS stripping, AES-256 ZIP bundling, screenshot catching, and local Wi-Fi QR transfers execute 100% locally on the user's PC and LAN.
- **Capabilities:**
  - `internetClient` + `privateNetworkClientServer`: used solely for the user-initiated ephemeral Local Wi-Fi QR Phone Drop HTTP server on the local subnet.
  - `runFullTrust`: required for `WH_MOUSE_LL` drag-shake detection, `Alt+Shift+D` global hotkey, clipboard listener, and local file operations.

---

## 3. Microsoft Store Listing Copy (EN + 8 Top-GDP Languages)

### English (en-US)
- **Title:** `SnapShelf — Floating Action Shelf & Offline File Engine`
- **Short Description:** `Shake while dragging any file to stage, merge PDFs, strip EXIF, ZIP with AES-256, or beam to your phone over Wi-Fi QR.`
- **Description:**
  > SnapShelf is a fast, native Windows 11 floating drop-shelf crafted by Preetam Shenoy—zero subscriptions, zero cloud uploads, and zero artificial nag delays.
  >
  > **Free Core (Zero Delay):**
  > • Shake your cursor while dragging files, folders, URLs, or text (or press Alt+Shift+D) to summon an always-on-top Mica shelf anywhere.
  > • Stage scattered items across folders and drag them all out in one motion.
  >
  > **SnapShelf Pro ($2.99 One-Time Lifetime Unlock):**
  > • 1-Click Offline PDF Merge & Shrink
  > • Batch Image Convert (HEIC/PNG/WebP/BMP -> JPG/PNG/WebP) & EXIF/GPS Strip
  > • Local Wi-Fi QR Phone Drop (scan with iPhone or Android—no cables or Bluetooth MTP)
  > • Auto-Catch Windows Screenshots (Win+Shift+S)
  > • AES-256 Smart ZIP & Persistent Color-Coded Project Shelves
- **Search Keywords:** `drop shelf, drag and drop, pdf merge offline, exif remover, wifi file transfer, qr share, zip, windows 11 utility`

### Localized Store Titles & Taglines (Weeks 3–4 Organic SEO)
- **German (de-DE):** `SnapShelf — Schwebende Aktions-Ablage & Offline-Datei-Engine` — *Schütteln Sie beim Ziehen einer Datei die Maus: PDFs lokal zusammenführen, EXIF entfernen, per WLAN-QR ans Handy senden.*
- **Japanese (ja-JP):** `SnapShelf — フローティングシェルフ＆オフラインファイルツール` — *ドラッグ中にマウスを振るだけで起動。PDF結合・圧縮、EXIF削除、暗号化ZIP、Wi-Fi QRスマホ転送をすべてローカルで高速処理。*
- **French (fr-FR):** `SnapShelf — Étagère flottante & Moteur de fichiers hors ligne` — *Secouez en glissant un fichier : fusionnez vos PDF, supprimez les données EXIF, créez des ZIP AES-256 ou transférez par QR Wi-Fi.*
- **Spanish (es-ES):** `SnapShelf — Estante flotante y motor de archivos sin conexión` — *Agita al arrastrar archivos para unir PDFs, limpiar metadatos EXIF, crear ZIP cifrados o enviar al móvil por QR Wi-Fi.*
- **Portuguese (pt-BR):** `SnapShelf — Prateleira flutuante e utilitário offline` — *Agite ao arrastar arquivos para mesclar PDFs, remover EXIF/GPS, compactar em ZIP AES-256 ou enviar para o celular via QR Wi-Fi.*
- **Korean (ko-KR):** `SnapShelf — 플로팅 드롭 셸프 & 오프라인 파일 엔진` — *파일을 드래그하며 흔들어 즉시 호출: 오프라인 PDF 병합·압축, EXIF 제거, AES-256 ZIP, Wi-Fi QR 스마트폰 전송.*
- **Chinese Simplified (zh-CN):** `SnapShelf — 悬浮拖放暂存架与离线文件引擎` — *拖动文件时摇晃鼠标即可呼出：离线合并压缩 PDF、批量转换并清除 EXIF/GPS、AES-256 加密压缩、局域网 Wi-Fi 扫码传手机。*
- **Hindi (hi-IN):** `SnapShelf — फ्लोटिंग एक्शन शेल्फ़ और ऑफ़लाइन फ़ाइल इंजन` — *फ़ाइल ड्रैग करते समय माउस हिलाएं: ऑफ़लाइन PDF मर्ज, EXIF/GPS हटाएं, AES-256 ZIP बनाएं या Wi-Fi QR से फ़ोन पर भेजें।*
