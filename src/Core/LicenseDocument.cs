using System.Collections.Generic;
using System.Linq;

namespace Boxing.Core;

public enum LicenseBlockKind
{
    Heading,
    Subheading,
    Body,
}

/// <summary>One run of literal text of the Licenses screen; it ends a line and may contain line breaks of its own.</summary>
public readonly record struct LicenseBlock(LicenseBlockKind Kind, string Text);

public sealed record CopyrightPart(IReadOnlyList<string> Copyright, string License);

public sealed record CopyrightComponent(string Name, IReadOnlyList<CopyrightPart> Parts);

public sealed record LicenseEntry(string Id, string Text);

/// <summary>
/// The text of the Licenses screen (docs/specs/licenses-screen.md), built from plain data. The engine's texts are passed in
/// unchanged; the screen shows each block literally, followed by a line break.
/// </summary>
public sealed class LicenseDocument
{
    public const string EngineIntro = "This game is made with the Godot Engine.";

    /// <summary>The .NET runtime notice, one line per paragraph so each wraps to the window.</summary>
    public const string DotNetNotice =
        "This game is written in C# and includes files from the .NET runtime. The .NET runtime is distributed under the MIT License, reproduced in full below.\n\n"
        + "The MIT License (MIT)\n\n"
        + "Copyright (c) .NET Foundation and Contributors\n\n"
        + "All rights reserved.\n\n"
        + "Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the \"Software\"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:\n\n"
        + "The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.\n\n"
        + "THE SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.";

    /// <summary>The four section headings, in screen order.</summary>
    public static readonly IReadOnlyList<string> SectionTitles = new[] { "Godot Engine", "Third-party components", "License texts", ".NET runtime" };

    private LicenseDocument(IReadOnlyList<LicenseBlock> blocks, IReadOnlyList<int> sectionParagraphs)
    {
        Blocks = blocks;
        SectionParagraphs = sectionParagraphs;
    }

    public IReadOnlyList<LicenseBlock> Blocks { get; }

    /// <summary>The line index (counting line breaks) of each section heading.</summary>
    public IReadOnlyList<int> SectionParagraphs { get; }

    /// <summary>The whole text as the screen holds it.</summary>
    public string PlainText => string.Concat(Blocks.Select(b => b.Text + "\n"));

    public static string SectionLabel(int section) => $"Section {section + 1} of {SectionTitles.Count}: {SectionTitles[section]}";

    public static LicenseDocument Build(string engineLicense, IReadOnlyList<CopyrightComponent> components, IReadOnlyList<LicenseEntry> licenses)
    {
        var blocks = new List<LicenseBlock>();
        var sections = new List<int>();
        var line = 0;

        void Add(LicenseBlockKind kind, string text)
        {
            blocks.Add(new LicenseBlock(kind, text));
            line += 1 + text.Count(c => c == '\n');
        }

        void Section()
        {
            if (sections.Count > 0)
            {
                Add(LicenseBlockKind.Body, string.Empty);
            }

            var title = SectionTitles[sections.Count];
            sections.Add(line);
            Add(LicenseBlockKind.Heading, title);
        }

        Section();
        Add(LicenseBlockKind.Body, EngineIntro + "\n");
        Add(LicenseBlockKind.Body, engineLicense);

        Section();
        foreach (var component in components)
        {
            var lines = new List<string> { component.Name };
            foreach (var part in component.Parts)
            {
                lines.AddRange(part.Copyright.Select(c => "Copyright: " + c));
                lines.Add("License: " + part.License);
            }

            Add(LicenseBlockKind.Body, string.Join('\n', lines) + "\n");
        }

        Section();
        foreach (var license in licenses)
        {
            Add(LicenseBlockKind.Subheading, license.Id);
            Add(LicenseBlockKind.Body, license.Text + "\n");
        }

        Section();
        Add(LicenseBlockKind.Body, DotNetNotice);

        return new LicenseDocument(blocks, sections);
    }
}
