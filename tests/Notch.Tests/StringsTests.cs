using System.Collections;
using System.Globalization;

namespace Notch.Tests;

public class StringsTests
{
    [Fact]
    public void EveryText_IsFilledAndFormatsCleanly()
    {
        var set = Strings.ResourceManager.GetResourceSet(CultureInfo.InvariantCulture, true, true)!;
        var count = 0;
        foreach (DictionaryEntry e in set)
        {
            var text = Assert.IsType<string>(e.Value);
            Assert.False(string.IsNullOrWhiteSpace(text), $"{e.Key} está vacío");
            _ = string.Format(text, "a", "b"); // lanza si hay llaves mal puestas o más de {1}
            count++;
        }
        Assert.True(count > 50);
    }

    [Fact]
    public void GeneratedClass_ReadsSpanish() => Assert.Equal("Ajustes", Strings.Settings);
}
