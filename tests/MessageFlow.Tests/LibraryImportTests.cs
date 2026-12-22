using System.IO;
using MessageFlow.App;
using MessageFlow.Data;
using Microsoft.EntityFrameworkCore;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace MessageFlow.Tests;

/// <summary>1.0.14: a PDF and a song file chosen by the operator really enter the library (made-up texts).</summary>
public class LibraryImportTests
{
    private static readonly string[] Lines =
    [
        "1 This document was made up for a test of the import.",
        "It holds a few plain sentences and nothing else at all.",
        "2 The second paragraph comes after the first one, as printed.",
        "Every word of the page must be found again in the library."
    ];

    private static void WritePdf(string path)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.TimesRoman);
        var page = builder.AddPage(PageSize.A4);
        for (var line = 0; line < Lines.Length; line++)
        {
            page.AddText(Lines[line], 12, new UglyToad.PdfPig.Core.PdfPoint(60, 760 - line * 16), font);
        }

        File.WriteAllBytes(path, builder.Build());
    }

    private static string Letters(string text) => string.Concat(text.Where(char.IsLetter));

    [Fact]
    public async Task A_pdf_and_a_song_enter_the_library_with_every_word_and_only_once()
    {
        var folder = Directory.CreateTempSubdirectory("mf-import-").FullName;
        try
        {
            await using var context = new MessageFlowDbContext(new DbContextOptionsBuilder<MessageFlowDbContext>()
                .UseSqlite($"Data Source={Path.Combine(folder, "library.db")};Pooling=False").Options);
            context.Database.EnsureCreated();
            var pdf = Path.Combine(folder, "A test document.pdf");
            WritePdf(pdf);
            var song = Path.Combine(folder, "Wimbo wa jaribio.txt");
            const string First = "Mstari wa kwanza\nwa jaribio, é à ç";
            const string Second = "Mstari wa pili";
            await File.WriteAllTextAsync(song, $"{First}\n\n{Second}\n");

            var service = new LocalLibraryImportService(context, Path.Combine(folder, "managed"));
            var document = await service.ScanAsync(pdf, LocalLibraryImportService.SermonType);
            var hymn = await service.ScanAsync(song, LocalLibraryImportService.SongType);
            Assert.True(document.CanImport, document.Status);
            Assert.True(hymn.CanImport, hymn.Status);
            Assert.Equal(2, await service.ImportAsync([document, hymn]));

            var saved = await context.Sermons.AsNoTracking().Include(sermon => sermon.Paragraphs).SingleAsync();
            var text = string.Join(' ', saved.Paragraphs.OrderBy(paragraph => paragraph.ParagraphNumber).Select(paragraph => paragraph.Text));
            Assert.Equal(Letters(string.Join(' ', Lines)), Letters(text));
            Assert.True(File.Exists(saved.SourceFilePath)); // the app keeps its own copy of the file
            var sections = (await context.Songs.AsNoTracking().Include(item => item.Sections).SingleAsync()).Sections.OrderBy(section => section.SectionOrder).ToList();
            Assert.Equal([First, Second], sections.Select(section => section.Text.ReplaceLineEndings("\n")));

            // The same files again: refused, not added twice.
            Assert.False((await service.ScanAsync(pdf, LocalLibraryImportService.SermonType)).CanImport);
            Assert.False((await service.ScanAsync(song, LocalLibraryImportService.SongType)).CanImport);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
