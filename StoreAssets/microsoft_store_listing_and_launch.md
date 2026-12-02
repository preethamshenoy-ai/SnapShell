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

- In Partner Center, declare that SnapShelf can access or transmit personal information. Files, pasted text, and screenshots can contain personal information. SnapShelf processes them locally and shares selected files over local Wi-Fi only when the user starts a phone drop.
- Use the public [SnapShelf privacy policy](../PRIVACY.md) URL in the Properties section. SnapShelf sends no file contents or analytics to the developer. Microsoft handles Store purchases and license checks.
- **Capabilities:**
  - `internetClient` + `privateNetworkClientServer`: used solely for the user-initiated ephemeral Local Wi-Fi QR Phone Drop HTTP server on the local subnet.
  - `runFullTrust`: required for `WH_MOUSE_LL` drag-shake detection, `Alt+Shift+D` global hotkey, clipboard listener, and local file operations.

---

## 3. Microsoft Store Listing Copy (EN + 8 Top-GDP Languages)

### English (en-US)
- **Product name:** `SnapShelf: Action Shelf & File Engine`
- **Short Description:** `Park files while you switch windows. Merge, compress, convert, ZIP, or send files over Wi-Fi without cloud uploads.`
- **Description:**
  > Moving files between folders, browsers, chats, and email should not mean reopening the same windows over and over. SnapShelf gives your files a temporary place to wait.
  >
  > **The shelf is free:**
  > • Shake the mouse while dragging, or press Alt+Shift+D, to summon SnapShelf beside your pointer.
  > • Collect files, folders, links, and text from different places.
  > • Drag one item—or everything—into another folder, website, chat, or email.
  > • Native Windows 11 design. No account, ads, analytics, or cloud storage.
  >
  > **Make it an offline toolkit with SnapShelf Pro (one-time purchase):**
  > • Merge or compress PDFs without uploading private documents
  > • Convert images and remove EXIF/GPS metadata
  > • Send files directly to a phone on the same Wi-Fi
  > • Auto-catch Windows screenshots
  > • Create standard or AES-256 encrypted ZIPs
  > • Keep color-coded project shelves across restarts
- **Search Keywords (Partner Center allows 7):** `file shelf, drag and drop, pdf merge offline, exif remover, wifi file transfer, encrypted zip`. Do not use other products' titles, such as "Windows 11": Store policy 10.1.3 failed certification for `windows 11 utility`.

### Localized Store Titles & Taglines (Weeks 3–4 Organic SEO)
- **German (de-DE):** `SnapShelf — Schwebende Aktions-Ablage & Offline-Datei-Engine` — *Schütteln Sie beim Ziehen einer Datei die Maus: PDFs lokal zusammenführen, EXIF entfernen, per WLAN-QR ans Handy senden.*
- **Japanese (ja-JP):** `SnapShelf — フローティングシェルフ＆オフラインファイルツール` — *ドラッグ中にマウスを振るだけで起動。PDF結合・圧縮、EXIF削除、暗号化ZIP、Wi-Fi QRスマホ転送をすべてローカルで高速処理。*
- **French (fr-FR):** `SnapShelf — Étagère flottante & Moteur de fichiers hors ligne` — *Secouez en glissant un fichier : fusionnez vos PDF, supprimez les données EXIF, créez des ZIP AES-256 ou transférez par QR Wi-Fi.*
- **Spanish (es-ES):** `SnapShelf — Estante flotante y motor de archivos sin conexión` — *Agita al arrastrar archivos para unir PDFs, limpiar metadatos EXIF, crear ZIP cifrados o enviar al móvil por QR Wi-Fi.*
- **Portuguese (pt-BR):** `SnapShelf — Prateleira flutuante e utilitário offline` — *Agite ao arrastar arquivos para mesclar PDFs, remover EXIF/GPS, compactar em ZIP AES-256 ou enviar para o celular via QR Wi-Fi.*
- **Korean (ko-KR):** `SnapShelf — 플로팅 드롭 셸프 & 오프라인 파일 엔진` — *파일을 드래그하며 흔들어 즉시 호출: 오프라인 PDF 병합·압축, EXIF 제거, AES-256 ZIP, Wi-Fi QR 스마트폰 전송.*
- **Chinese Simplified (zh-CN):** `SnapShelf — 悬浮拖放暂存架与离线文件引擎` — *拖动文件时摇晃鼠标即可呼出：离线合并压缩 PDF、批量转换并清除 EXIF/GPS、AES-256 加密压缩、局域网 Wi-Fi 扫码传手机。*
- **Hindi (hi-IN):** `SnapShelf — फ्लोटिंग एक्शन शेल्फ़ और ऑफ़लाइन फ़ाइल इंजन` — *फ़ाइल ड्रैग करते समय माउस हिलाएं: ऑफ़लाइन PDF मर्ज, EXIF/GPS हटाएं, AES-256 ZIP बनाएं या Wi-Fi QR से फ़ोन पर भेजें।*
