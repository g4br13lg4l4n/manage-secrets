using ManageSecrets.Core.Models;
using ManageSecrets.Core.Passwords;

namespace ManageSecrets.Core.Tests;

public class PasswordGeneratorTests
{
    [Theory]
    [InlineData(4)]
    [InlineData(20)]
    [InlineData(128)]
    public void Generate_RespectsLength(int length)
    {
        var password = PasswordGenerator.Generate(new PasswordGeneratorOptions { Length = length });
        Assert.Equal(length, password.Length);
    }

    [Fact]
    public void Generate_AlwaysIncludesEverySelectedClass()
    {
        var options = new PasswordGeneratorOptions { Length = 8, MinDigits = 2, MinSymbols = 2 };
        for (var i = 0; i < 300; i++)
        {
            var p = PasswordGenerator.Generate(options);
            Assert.Contains(p, char.IsLower);
            Assert.Contains(p, char.IsUpper);
            Assert.True(p.Count(char.IsDigit) >= 2);
            Assert.True(p.Count(c => PasswordGeneratorOptions.DefaultSymbols.Contains(c)) >= 2);
        }
    }

    [Fact]
    public void Generate_OnlyUsesSelectedClasses()
    {
        var options = new PasswordGeneratorOptions
        {
            Length = 64,
            IncludeUppercase = false,
            IncludeSymbols = false,
        };

        var p = PasswordGenerator.Generate(options);

        Assert.All(p, c => Assert.True(char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c)));
    }

    [Fact]
    public void Generate_ExcludesAmbiguousAndCustomCharacters()
    {
        var options = new PasswordGeneratorOptions { Length = 128, ExcludeAmbiguous = true, ExcludedCharacters = "abc#" };
        for (var i = 0; i < 50; i++)
        {
            var p = PasswordGenerator.Generate(options);
            Assert.DoesNotContain(p, c => PasswordGenerator.AmbiguousCharacters.Contains(c) || "abc#".Contains(c));
        }
    }

    [Fact]
    public void Generate_UsesCustomSymbolSet()
    {
        var options = new PasswordGeneratorOptions { Length = 40, SymbolSet = "-_", MinSymbols = 3 };
        var p = PasswordGenerator.Generate(options);

        Assert.All(p.Where(c => !char.IsLetterOrDigit(c)), c => Assert.Contains(c, "-_"));
        Assert.True(p.Count(c => c is '-' or '_') >= 3);
    }

    [Fact]
    public void Generate_ProducesUniqueValues()
    {
        var options = new PasswordGeneratorOptions { Length = 16 };
        var set = new HashSet<string>();
        for (var i = 0; i < 2000; i++) set.Add(PasswordGenerator.Generate(options));

        Assert.Equal(2000, set.Count);
    }

    [Fact]
    public void Validate_ReportsInvalidConfigurations()
    {
        Assert.NotNull(PasswordGenerator.Validate(new PasswordGeneratorOptions { IncludeLowercase = false, IncludeUppercase = false, IncludeDigits = false, IncludeSymbols = false }));
        Assert.NotNull(PasswordGenerator.Validate(new PasswordGeneratorOptions { Length = 3 }));
        Assert.NotNull(PasswordGenerator.Validate(new PasswordGeneratorOptions { Length = 6, MinDigits = 5, MinSymbols = 5 }));
        Assert.NotNull(PasswordGenerator.Validate(new PasswordGeneratorOptions { IncludeDigits = true, ExcludedCharacters = "0123456789" }));
        Assert.Null(PasswordGenerator.Validate(new PasswordGeneratorOptions()));
        Assert.Throws<ArgumentException>(() => PasswordGenerator.Generate(new PasswordGeneratorOptions { Length = 1000 }));
    }

    [Fact]
    public void EstimateEntropy_MatchesAlphabetSize()
    {
        var options = new PasswordGeneratorOptions { Length = 10, IncludeUppercase = false, IncludeSymbols = false, IncludeLowercase = false };
        Assert.Equal(10 * Math.Log2(10), PasswordGenerator.EstimateEntropyBits(options), 3);
    }
}

public class PasswordStrengthTests
{
    [Theory]
    [InlineData("")]
    [InlineData("123456")]
    [InlineData("password")]
    [InlineData("Password123!")]
    [InlineData("contraseña")]
    [InlineData("qwerty")]
    public void CommonOrEmptyPasswords_AreVeryWeak(string password)
    {
        Assert.Equal(StrengthLevel.VeryWeak, PasswordStrengthEstimator.Evaluate(password).Level);
    }

    [Theory]
    [InlineData("aaaaaaaaaaaa")]
    [InlineData("abcdefgh1234")]
    [InlineData("qwertyuiop12")]
    [InlineData("Maria1990")]
    public void PatternedPasswords_AreAtMostWeak(string password)
    {
        Assert.True(PasswordStrengthEstimator.Evaluate(password).Level <= StrengthLevel.Weak, password);
    }

    [Fact]
    public void GeneratedPasswords_AreStrong()
    {
        for (var i = 0; i < 100; i++)
        {
            var p = PasswordGenerator.Generate(new PasswordGeneratorOptions { Length = 16 });
            Assert.True(PasswordStrengthEstimator.Evaluate(p).Level >= StrengthLevel.Strong, p);
        }
    }

    [Fact]
    public void LongPassphrase_IsStrong()
    {
        var result = PasswordStrengthEstimator.Evaluate("tlacuache-nopal-cometa-brújula");
        Assert.True(result.Level >= StrengthLevel.Strong, result.EntropyBits.ToString());
    }

    [Fact]
    public void ShortPassword_IsCappedAndWarned()
    {
        var result = PasswordStrengthEstimator.Evaluate("X#9k!q");
        Assert.True(result.Level <= StrengthLevel.Weak);
        Assert.NotEmpty(result.Warnings);
    }

    [Fact]
    public void MasterPolicy_RequiresLengthAndStrength()
    {
        Assert.NotEmpty(MasterPasswordPolicy.GetViolations("Corta#1"));
        Assert.NotEmpty(MasterPasswordPolicy.GetViolations("password1234567"));
        Assert.Empty(MasterPasswordPolicy.GetViolations("Mi-Boveda-Segura-2b!Tq"));
    }
}

public class SecurityAnalyzerTests
{
    [Fact]
    public void Analyze_FindsWeakReusedAndOldPasswords()
    {
        var now = DateTimeOffset.Now;
        var shared = "Compartida-Larga-9#xQ";
        var entries = new List<VaultEntry>
        {
            new() { Title = "A", Password = shared, PasswordChangedAt = now },
            new() { Title = "B", Password = shared, PasswordChangedAt = now },
            new() { Title = "C", Password = "123456", PasswordChangedAt = now },
            new() { Title = "D", Password = "Unica-Y-Fuerte-77!zP", PasswordChangedAt = now.AddDays(-400) },
            new() { Title = "E", Password = "" },
        };

        var report = SecurityAnalyzer.Analyze(entries, now);

        Assert.Equal(1, report.WeakCount);
        Assert.Equal(2, report.ReusedCount);
        Assert.Equal(1, report.OldCount);
        Assert.Equal(1, report.For(entries[0].Id).ReusedWith);
        Assert.True(report.For(entries[2].Id).IsWeak);
        Assert.True(report.For(entries[3].Id).IsOld);
        Assert.False(report.For(entries[4].Id).HasAny);
        Assert.Equal(25, report.Score); // 1 de 4 entradas con contraseña está sana (D: antigua pero no débil ni repetida)
    }
}
