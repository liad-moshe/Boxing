using System;
using System.Linq;
using Xunit;

namespace Boxing.Core.Tests;

public class LicenseDocumentTests
{
    private const string EngineText = "Copyright (c) [yyyy] <name>\nPermission is granted.\n";
    private const string FirstLicenseText = "First license\n\n  Copyright (c) [yyyy] <name> [b]not bold[/b]";
    private const string SecondLicenseText = "Second license text";

    // Typed here on purpose, from the spec: the notice in Core must match it exactly.
    private static readonly string[] Notice =
    {
        "This game is written in C# and includes files from the .NET runtime. The .NET runtime is distributed under the MIT License, reproduced in full below.",
        "The MIT License (MIT)",
        "Copyright (c) .NET Foundation and Contributors",
        "All rights reserved.",
        "Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the \"Software\"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:",
        "The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.",
        "THE SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.",
    };

    private static LicenseDocument Sample() => LicenseDocument.Build(
        EngineText,
        new[]
        {
            new CopyrightComponent("Alpha Lib", new[] { new CopyrightPart(new[] { "2001, Ann <ann@example.org>" }, "Lic-One") }),
            new CopyrightComponent("Beta Lib", new[]
            {
                new CopyrightPart(new[] { "2002, Bob", "2003, Cy [and others]" }, "Lic-One"),
                new CopyrightPart(new[] { "2004, Dee" }, "Lic-Two"),
            }),
        },
        new[] { new LicenseEntry("Lic-One", FirstLicenseText), new LicenseEntry("Lic-Two", SecondLicenseText) });

    private static int Count(string text, string part) => (text.Length - text.Replace(part, string.Empty, StringComparison.Ordinal).Length) / part.Length;

    [Fact]
    public void HasTheFourSections_InOrder_EachStartingWithAHeading()
    {
        var doc = Sample();
        var headings = doc.Blocks.Where(b => b.Kind == LicenseBlockKind.Heading).Select(b => b.Text).ToArray();
        Assert.Equal(new[] { "Godot Engine", "Third-party components", "License texts", ".NET runtime" }, headings);
        Assert.Equal(headings, LicenseDocument.SectionTitles);
        Assert.Equal(LicenseBlockKind.Heading, doc.Blocks[0].Kind);
    }

    [Fact]
    public void EveryInput_AppearsOncePerEntry_Unchanged()
    {
        var doc = Sample();
        var text = doc.PlainText;
        Assert.Equal(1, Count(text, "This game is made with the Godot Engine."));
        Assert.Equal(1, Count(text, EngineText));
        foreach (var once in new[] { "Alpha Lib", "Beta Lib", "Copyright: 2001, Ann <ann@example.org>", "Copyright: 2002, Bob", "Copyright: 2003, Cy [and others]", "Copyright: 2004, Dee", FirstLicenseText, SecondLicenseText })
        {
            Assert.Equal(1, Count(text, once));
        }

        Assert.Equal(2, Count(text, "License: Lic-One"));
        Assert.Equal(1, Count(text, "License: Lic-Two"));
        Assert.Equal(new[] { "Lic-One", "Lic-Two" }, doc.Blocks.Where(b => b.Kind == LicenseBlockKind.Subheading).Select(b => b.Text));
    }

    [Fact]
    public void Components_KeepEngineOrder_NameThenCopyrightThenLicense()
    {
        var text = Sample().PlainText;
        Assert.Contains("Alpha Lib\nCopyright: 2001, Ann <ann@example.org>\nLicense: Lic-One\n", text, StringComparison.Ordinal);
        Assert.Contains("Beta Lib\nCopyright: 2002, Bob\nCopyright: 2003, Cy [and others]\nLicense: Lic-One\nCopyright: 2004, Dee\nLicense: Lic-Two\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void SectionFour_IsTheSpecNotice()
    {
        var doc = Sample();
        var last = doc.Blocks.ToList().FindLastIndex(b => b.Kind == LicenseBlockKind.Heading);
        var body = string.Join('\n', doc.Blocks.Skip(last + 1).Select(b => b.Text));
        Assert.Equal(string.Join("\n\n", Notice), body);
    }

    [Fact]
    public void SectionParagraphs_PointAtTheHeadingLines()
    {
        var doc = Sample();
        var lines = doc.PlainText.Split('\n');
        Assert.Equal(4, doc.SectionParagraphs.Count);
        Assert.Equal(0, doc.SectionParagraphs[0]);
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(LicenseDocument.SectionTitles[i], lines[doc.SectionParagraphs[i]]);
        }
    }

    [Fact]
    public void SectionLabel_NamesNumberAndTitle()
    {
        Assert.Equal("Section 2 of 4: Third-party components", LicenseDocument.SectionLabel(1));
    }
}
