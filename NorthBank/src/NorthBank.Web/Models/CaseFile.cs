namespace NorthBank.Web.Models;

// in its own table, so the list of notes does not load the files too
public class CaseFile
{
    public long CaseNoteId { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public byte[] Content { get; set; } = [];
}
