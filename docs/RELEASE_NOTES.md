<!-- version: 0.7.0-beta.5 -->
**ベータ版です。** 0.7.0 の正式版の前に、プロンプター（個人用カンペ）を試していただくための版です。気づいた点があれば Issue で教えてください。

プロンプターの HUD 表示を VR で使いやすくしました。

### 追加

- **右スティックを前に倒すと、リモコンが右手に来ます（VR）。** HUD でリモコンを持っていないとき、右スティックを前に倒すと、リモコンが最大 3 秒間右手についてきます。そのままグリップを握れば持てます。
- **カードを隠すときの進み具合がリングでわかります。** 右スティックを下に倒している間、カードの中心に円いリングが出て 0.5 秒で満ちます。中には「隠す」か「表示」と出ます。

### 修正

- HUD のカードを隠したとき、細い線が残っていたのを直しました。隠すとカードは完全に消えます。

プロンプターの機能全体は [0.7.0-beta.1](https://github.com/TenteEEEE/vrchat-world-utsushi/releases/tag/0.7.0-beta.1) のリリースノートを、直前の修正は [0.7.0-beta.4](https://github.com/TenteEEEE/vrchat-world-utsushi/releases/tag/0.7.0-beta.4) を参照してください。

### 更新時の注意

- プレリリース版なので、VCC の設定で **Show Pre-release Packages** をオンにしたときだけ一覧に出ます。
- すでに置いてあるプロンプターは、**Tools → TenteEEEE → Utsushi → プロンプターを作り直す** で作り直してください（データ元と台本の範囲はそのまま残ります）。リングは作り直したプロンプターで表示されます。

### インストール

VCC の一覧 [TenteEEEE VPM Repository](https://tenteeeee.github.io/vpm-repos/) で Show Pre-release Packages をオンにしてから、**Utsushi 0.7.0-beta.5** を追加してください。手動で導入する場合は、添付の `.unitypackage` を使えます。

詳しい手順は [日本語 README](https://github.com/TenteEEEE/vrchat-world-utsushi/blob/main/README.ja.md) を参照してください。
