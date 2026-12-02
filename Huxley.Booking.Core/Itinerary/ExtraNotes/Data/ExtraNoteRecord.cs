using Huxley.Booking.Core.Helpers;
using Huxley.Itinerary.Domain.ExtraNotes;

namespace Huxley.Booking.Core.Itinerary.ExtraNotes.Data;

public class ExtraNoteRecord
{
    public string ExtraNotesId { get; set; }
    public string FileNumber { get; set; }
    public string NoteText1 { get; set; }
    public string NoteText2 { get; set; }
    public string NoteText3 { get; set; }
    public string NoteText4 { get; set; }
    public string NoteText5 { get; set; }
    public string NoteText6 { get; set; }
    public string NoteDate { get; set; }
    public string NoteTime { get; set; }
    public string Block { get; set; }
}

public static class ExtraNoteRecordExtensions
{
    public static IEnumerable<ExtraNote> ToDomainModels(this IEnumerable<ExtraNoteRecord> records)
    {
        return records.Select(r => r.ToExtraNote());
    }

    public static IEnumerable<ExtraNoteRecord> MapFromDomain(IEnumerable<ExtraNote> notes, string fileNumber)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileNumber);

        var rowNumber = 1;
        foreach (var note in notes)
        {
            var lines = SplitIntoNoteLines(note.NotesText);

            yield return new ExtraNoteRecord
            {
                ExtraNotesId = rowNumber++.ToString(),
                FileNumber = fileNumber,
                NoteText1 = lines[0],
                NoteText2 = lines[1],
                NoteText3 = lines[2],
                NoteText4 = lines[3],
                NoteText5 = lines[4],
                NoteText6 = lines[5],
                NoteDate = note.NoteDateTime.ToTarscDate(),
                NoteTime = note.NoteDateTime.ToTarscTime(),
                Block = note.Block
            };
        }
    }

    // TARSC holds a note as six separate 60-character columns, so the domain's single string is cut
    // back into those. Anything past 360 characters has nowhere to go and is dropped.
    private const int NoteLineLength = 60;
    private const int NoteLineCount = 6;

    private static string[] SplitIntoNoteLines(string text)
    {
        var lines = new string[NoteLineCount];
        var remaining = text ?? "";

        for (var i = 0; i < NoteLineCount; i++)
        {
            if (remaining.Length == 0)
            {
                lines[i] = "";
                continue;
            }

            var take = Math.Min(NoteLineLength, remaining.Length);
            lines[i] = remaining[..take];
            remaining = remaining[take..];
        }

        return lines;
    }

    public static ExtraNote ToExtraNote(this ExtraNoteRecord record)
    {
        // Combine Notes
        var notes =
            $"{record.NoteText1} {record.NoteText2} {record.NoteText3} {record.NoteText4} {record.NoteText5} {record.NoteText6}";

        var domain = ExtraNote.Create(record.NoteDate.ParseDateTime(record.NoteTime), notes ?? string.Empty);

        domain.FileNumber = record.FileNumber;
        domain.Block = record.Block;

        return domain;
    }
}