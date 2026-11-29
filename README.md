# Korean Idle Toolkit for Unity

Small, dependency-free helpers I extracted from my own Korean mobile idle RPG.
They solve the same problems every Korean idle / RPG game runs into, so you don't have to write them again.

| Helper | What it does |
|---|---|
| `KoreanNumber` | Formats big numbers the Korean way: `17,225,000 → 1,722만`, `352,000,000 → 3.52억` |
| `NicknameValidator` | Unicode-safe nickname checks for Hangul: hidden characters, broken emoji, double spaces, NFC normalization |
| `SafeSaveFile` | Crash-safe save files: a power loss or app kill never destroys the last good save |
| `ScreenFader` | One-line screen transition with no setup |

[한국어 설명은 아래에 있어요](#한국어)

## Install

**Package Manager → + → Add package from git URL**

```
https://github.com/YOUR_GITHUB_ID/korean-idle-toolkit.git
```

Or copy the `Runtime` folder into your `Assets`. Requires Unity 2021.3 or newer. No other dependencies besides uGUI.

## Usage

### KoreanNumber

```csharp
using KoreanIdleToolkit;

KoreanNumber.Format(999999L);      // "999,999"   (exact below 1,000,000; change with KoreanNumber.ExactBelow)
KoreanNumber.Format(17225000L);    // "1,722만"
KoreanNumber.Format(199999999L);   // "1.999억"   (long values are truncated, never rounded up)
KoreanNumber.Format(12345d);       // "1.2만"     (double: damage, combat power)
```

Units: 만 (10⁴), 억 (10⁸), 조 (10¹²), 경 (10¹⁶), 해 (10²⁰). Values of 10²⁴ and above use scientific notation.
Use `long` for currency so the player never sees more than they own.

### NicknameValidator

```csharp
var result = NicknameValidator.Validate(input, minLength: 2, maxLength: 12);
if (result.IsValid) SaveName(result.NormalizedName);  // always store the normalized name
else ShowError(result.KoreanMessage(2, 12));           // "닉네임은 2~12글자로 입력해 주세요."
```

Rejects: zero-width and other invisible characters, RTL overrides, newlines, broken surrogate pairs, symbols, double spaces.
Allows: letters of any language, digits, single spaces. Decomposed Hangul jamo is normalized to NFC, so `NicknameValidator.SameName` treats visually identical names as equal.
Length counts Unicode characters, so an emoji or rare Hanja counts as one.

### SafeSaveFile

```csharp
var save = new SafeSaveFile(
    Path.Combine(Application.persistentDataPath, "save.json"),
    payload => IsMyValidSave(payload) ? SavePayloadCheck.Valid : SavePayloadCheck.Invalid);

save.TrySave(json);
if (save.TryLoad(out string json)) Load(json);
if (save.IsReadOnly) ShowWarning(save.LastError);
```

You keep full control of the save format; the class only handles the file safely:

- Writes go to `save.json.tmp`, are flushed to disk, then swapped in atomically.
- The previous good save is kept as `save.json.bak`.
- On load, an unfinished write or the backup is used when the main file is damaged.
- Damaged files are copied aside (`save.json.invalid-…`) rather than overwritten.
- If saves exist but none is readable, or one comes from a newer game version, writing is blocked so nothing is lost.

`SafeSaveFile` does not encrypt or sign data. Add that in your own format if you need it.

### ScreenFader

```csharp
SwitchToBossRoom();
ScreenFader.Reveal();               // hides the switch, then fades in (0.05 s hold, 0.34 s fade)
ScreenFader.Reveal(0.1f, 0.5f);     // custom timing
ScreenFader.CoverColor = Color.black;
```

Creates its own top-most overlay canvas, never blocks input, and survives scene loads.

## Tests

Edit-mode tests are in `Tests/Editor`. To run them, add this package to `testables` in your project's `Packages/manifest.json`:

```json
"testables": ["com.lucaslee.korean-idle-toolkit"]
```

Then open **Window → General → Test Runner**.

## Contributing

Issues and pull requests are welcome, especially:
- more units or locales (e.g. Japanese 万/億/兆)
- profanity-list hooks for nicknames
- WebGL / console platform notes for `SafeSaveFile`

## License

MIT. See [LICENSE](LICENSE).

---

## 한국어

한국 방치형·RPG 모바일 게임을 만들면서 직접 쓰던 도구를 떼어 내 공개한 Unity 패키지예요.

- **KoreanNumber:** 큰 숫자를 만·억·조·경·해 단위로 보여 줘요. 재화(`long`)는 버림 처리해서 가진 것보다 많아 보이지 않아요.
- **NicknameValidator:** 한글 닉네임 검사기예요. 숨은 문자, 깨진 이모지, 연속 공백을 막고, 자모가 분리된 한글을 하나로 합쳐(NFC) 저장해요. 오류 안내 문구도 한국어로 제공해요.
- **SafeSaveFile:** 저장 중에 앱이 꺼지거나 전원이 나가도 마지막 정상 저장본이 지워지지 않게 해 줘요. 저장 형식은 직접 정하면 돼요.
- **ScreenFader:** 화면이 바뀔 때 한 줄로 부드럽게 페이드인시켜요.

설치는 Package Manager에서 *Add package from git URL*로 이 저장소 주소를 넣으면 돼요. 버그 제보와 PR은 언제든 환영해요.
