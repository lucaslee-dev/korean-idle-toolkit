using System;
using System.Globalization;
using System.Text;

namespace KoreanIdleToolkit
{
    public enum NicknameStatus { Valid, Empty, TooShort, TooLong, InvalidCharacter, InvalidSpacing, InvalidUnicode }

    public struct NicknameResult
    {
        public readonly NicknameStatus Status;
        /// <summary>Trimmed, NFC-normalized name. Store this, not the raw input.</summary>
        public readonly string NormalizedName;
        /// <summary>Length in Unicode characters (an emoji or a rare Hanja counts as one).</summary>
        public readonly int Length;
        public bool IsValid { get { return Status == NicknameStatus.Valid; } }

        public NicknameResult(NicknameStatus status, string normalizedName, int length)
        {
            Status = status;
            NormalizedName = normalizedName;
            Length = length;
        }

        /// <summary>A short Korean message to show the player.</summary>
        public string KoreanMessage(int min, int max)
        {
            switch (Status)
            {
                case NicknameStatus.Valid: return "사용할 수 있는 닉네임이에요.";
                case NicknameStatus.Empty: return "닉네임을 입력해 주세요.";
                case NicknameStatus.TooShort:
                case NicknameStatus.TooLong: return "닉네임은 " + min + "~" + max + "글자로 입력해 주세요.";
                case NicknameStatus.InvalidSpacing: return "공백은 한 칸만 사용할 수 있어요.";
                case NicknameStatus.InvalidUnicode: return "올바르지 않은 문자가 포함되어 있어요.";
                default: return "문자, 숫자, 한 칸 공백만 사용할 수 있어요.";
            }
        }
    }

    /// <summary>
    /// Validates player nicknames for Korean (and other Unicode) games. Rejects hidden control and format
    /// characters (zero-width spaces, RTL overrides, newlines), broken surrogate pairs, symbols and double spaces,
    /// and normalizes Hangul to NFC so visually identical names compare equal.
    /// </summary>
    public static class NicknameValidator
    {
        public static NicknameResult Validate(string raw, int minLength = 2, int maxLength = 12)
        {
            if (raw == null) return new NicknameResult(NicknameStatus.Empty, "", 0);

            // Reject hidden characters before trimming: a trailing newline is not part of a name.
            for (int i = 0; i < raw.Length; i++)
            {
                if (char.IsHighSurrogate(raw[i]))
                {
                    if (i + 1 >= raw.Length || !char.IsLowSurrogate(raw[i + 1]))
                        return new NicknameResult(NicknameStatus.InvalidUnicode, "", 0);
                }
                else if (char.IsLowSurrogate(raw[i]))
                    return new NicknameResult(NicknameStatus.InvalidUnicode, "", 0);

                UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(raw, i);
                if (category == UnicodeCategory.Control || category == UnicodeCategory.Format ||
                    category == UnicodeCategory.LineSeparator || category == UnicodeCategory.ParagraphSeparator)
                    return new NicknameResult(NicknameStatus.InvalidCharacter, "", 0);
                if (char.IsHighSurrogate(raw[i])) i++;
            }

            string name;
            try { name = raw.Trim(' ').Normalize(NormalizationForm.FormC); }
            catch (ArgumentException) { return new NicknameResult(NicknameStatus.InvalidUnicode, "", 0); }
            if (name.Length == 0) return new NicknameResult(NicknameStatus.Empty, name, 0);

            int count = 0;
            bool afterLetter = false, afterSpace = false;
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(name, i);
                count++;
                if (IsLetter(category)) { afterLetter = true; afterSpace = false; }
                else if (category == UnicodeCategory.DecimalDigitNumber) { afterLetter = false; afterSpace = false; }
                else if (category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.SpacingCombiningMark)
                {
                    if (!afterLetter) return new NicknameResult(NicknameStatus.InvalidCharacter, name, count);
                    afterSpace = false;
                }
                else if (c == ' ')
                {
                    if (afterSpace) return new NicknameResult(NicknameStatus.InvalidSpacing, name, count);
                    afterSpace = true;
                    afterLetter = false;
                }
                else return new NicknameResult(NicknameStatus.InvalidCharacter, name, count);
                if (char.IsHighSurrogate(c)) i++;
            }

            if (count < minLength) return new NicknameResult(NicknameStatus.TooShort, name, count);
            if (count > maxLength) return new NicknameResult(NicknameStatus.TooLong, name, count);
            return new NicknameResult(NicknameStatus.Valid, name, count);
        }

        /// <summary>True when two names are the same after trimming and NFC normalization.</summary>
        public static bool SameName(string a, string b)
        {
            if (a == null || b == null) return false;
            if (string.Equals(a, b, StringComparison.Ordinal)) return true;
            try
            {
                return string.Equals(a.Trim(' ').Normalize(NormalizationForm.FormC),
                    b.Trim(' ').Normalize(NormalizationForm.FormC), StringComparison.Ordinal);
            }
            catch (ArgumentException) { return false; }
        }

        private static bool IsLetter(UnicodeCategory category)
        {
            return category == UnicodeCategory.UppercaseLetter || category == UnicodeCategory.LowercaseLetter ||
                   category == UnicodeCategory.TitlecaseLetter || category == UnicodeCategory.ModifierLetter ||
                   category == UnicodeCategory.OtherLetter;
        }
    }
}
