using System;
using System.IO;
using NUnit.Framework;

namespace KoreanIdleToolkit.Tests
{
    public class KoreanNumberTests
    {
        [TestCase(0L, "0")]
        [TestCase(999999L, "999,999")]
        [TestCase(1000000L, "100만")]
        [TestCase(17225000L, "1,722만")]
        [TestCase(352000000L, "3.52억")]
        [TestCase(1234567890123L, "1.234조")]
        [TestCase(-17225000L, "-1,722만")]
        public void FormatsExactAmounts(long value, string expected)
        {
            Assert.AreEqual(expected, KoreanNumber.Format(value));
        }

        [Test]
        public void ExactAmountsNeverRoundUp()
        {
            Assert.AreEqual("1.999억", KoreanNumber.Format(199999999L));
        }

        [TestCase(12345d, "1.2만")]
        [TestCase(59018000d, "5,902만")]
        [TestCase(250000000d, "2.5억")]
        [TestCase(999d, "999")]
        public void FormatsLargeDoubles(double value, string expected)
        {
            Assert.AreEqual(expected, KoreanNumber.Format(value));
        }

        [Test]
        public void HandlesInvalidDoubles()
        {
            Assert.AreEqual("—", KoreanNumber.Format(double.NaN));
            Assert.AreEqual("—", KoreanNumber.Format(double.PositiveInfinity));
        }
    }

    public class NicknameValidatorTests
    {
        [TestCase("용사", NicknameStatus.Valid)]
        [TestCase("  용사 123 ", NicknameStatus.Valid)]
        [TestCase("Hero Kim", NicknameStatus.Valid)]
        [TestCase("", NicknameStatus.Empty)]
        [TestCase("   ", NicknameStatus.Empty)]
        [TestCase("가", NicknameStatus.TooShort)]
        [TestCase("가나다라마바사아자차카타파", NicknameStatus.TooLong)]
        [TestCase("용사  김", NicknameStatus.InvalidSpacing)]
        [TestCase("용사!", NicknameStatus.InvalidCharacter)]
        [TestCase("용​사", NicknameStatus.InvalidCharacter)]
        [TestCase("용사\n", NicknameStatus.InvalidCharacter)]
        public void Classifies(string input, NicknameStatus expected)
        {
            Assert.AreEqual(expected, NicknameValidator.Validate(input).Status);
        }

        [Test]
        public void RejectsBrokenSurrogate()
        {
            Assert.AreEqual(NicknameStatus.InvalidUnicode, NicknameValidator.Validate("용사\uD800").Status);
        }

        [Test]
        public void NormalizesDecomposedHangul()
        {
            string decomposed = "가나"; // 가나 written as separate jamo
            var result = NicknameValidator.Validate(decomposed);
            Assert.IsTrue(result.IsValid);
            Assert.AreEqual("가나", result.NormalizedName);
            Assert.IsTrue(NicknameValidator.SameName(decomposed, "가나"));
        }

        [Test]
        public void CustomLengthLimits()
        {
            Assert.AreEqual(NicknameStatus.TooLong, NicknameValidator.Validate("abcdef", 2, 5).Status);
        }
    }

    public class SafeSaveFileTests
    {
        private string dir;
        private string file;

        private static SavePayloadCheck Check(string payload)
        {
            if (payload == null || !payload.StartsWith("v1:")) return SavePayloadCheck.Invalid;
            return SavePayloadCheck.Valid;
        }

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "kit-save-" + Guid.NewGuid().ToString("N"));
            file = Path.Combine(dir, "save.txt");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        [Test]
        public void NewPlayerHasNoSave()
        {
            string payload;
            Assert.IsFalse(new SafeSaveFile(file, Check).TryLoad(out payload));
        }

        [Test]
        public void SavesAndLoads()
        {
            var store = new SafeSaveFile(file, Check);
            Assert.IsTrue(store.TrySave("v1:a"));
            Assert.IsTrue(store.TrySave("v1:b"));
            string payload;
            Assert.IsTrue(store.TryLoad(out payload));
            Assert.AreEqual("v1:b", payload);
            Assert.AreEqual("v1:a", File.ReadAllText(file + ".bak"));
        }

        [Test]
        public void RecoversFromDamagedMainFile()
        {
            var store = new SafeSaveFile(file, Check);
            store.TrySave("v1:a");
            store.TrySave("v1:b");
            File.WriteAllText(file, "garbage");
            string payload;
            Assert.IsTrue(store.TryLoad(out payload));
            Assert.AreEqual("v1:a", payload);
            Assert.IsTrue(store.RecoveredFromBackup);
        }

        [Test]
        public void RecoversUnfinishedWrite()
        {
            var store = new SafeSaveFile(file, Check);
            store.TrySave("v1:a");
            File.WriteAllText(file + ".tmp", "v1:newest");
            string payload;
            Assert.IsTrue(store.TryLoad(out payload));
            Assert.AreEqual("v1:newest", payload);
        }

        [Test]
        public void RefusesInvalidPayload()
        {
            var store = new SafeSaveFile(file, Check);
            Assert.IsFalse(store.TrySave("not a save"));
            Assert.IsFalse(File.Exists(file));
        }

        [Test]
        public void BlocksWritesWhenEverythingIsDamaged()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(file, "garbage");
            var store = new SafeSaveFile(file, Check);
            Assert.IsFalse(store.TrySave("v1:a"));
            Assert.IsTrue(store.IsReadOnly);
            Assert.AreEqual("garbage", File.ReadAllText(file));
        }
    }
}
