using Syzygy.Client;

namespace Syzygy.Client.Tests;

public class WriteTests
{
    [Theory]
    [InlineData("~$report.docx", true)]
    [InlineData("~WRL0001.tmp", true)]
    [InlineData("~WRS0002.TMP", true)]
    [InlineData("data.tmp", true)]
    [InlineData(".~lock.report.odt#", true)]
    [InlineData("desktop.ini", true)]
    [InlineData("THUMBS.DB", true)]
    [InlineData("report.docx", false)]
    [InlineData("a~$b.txt", false)]
    [InlineData("tmp.txt", false)]
    public void IgnoreList(string name, bool ignored) => Assert.Equal(ignored, WriteRules.IsIgnored(name));

    [Fact]
    public void HiddenTemporaryFilesAreIgnored()
    {
        Assert.True(WriteRules.IsIgnored("x.dat", FileAttributes.Hidden | FileAttributes.Temporary));
        Assert.False(WriteRules.IsIgnored("x.dat", FileAttributes.Hidden));
        Assert.True(WriteRules.IsIgnoredPath(@"Acct\~$a.docx"));
        Assert.False(WriteRules.IsIgnoredPath(@"Acct\dir\a.docx"));
    }

    [Theory]
    [InlineData("doc.docx", "~WRL0001.tmp", true)]
    [InlineData("book.xlsx", "A1B2C3D4", true)]
    [InlineData("a.txt", "b.txt", false)]
    [InlineData("README", "README2", false)]
    public void SaveTempRenameHeuristic(string orig, string renamed, bool expected) => Assert.Equal(expected, WriteRules.LooksLikeSaveTemp(orig, renamed));

    [Fact]
    public void ConflictNameKeepsExtensionAndIsUnique()
    {
        Assert.Equal("a (PC conflict).docx", WriteRules.ConflictName("a.docx", "PC", _ => false));
        Assert.Equal("a (PC conflict) (2).docx", WriteRules.ConflictName("a.docx", "PC", n => n == "a (PC conflict).docx"));
        Assert.Equal("notes (PC conflict)", WriteRules.ConflictName("notes", "PC", _ => false));
    }

    [Fact]
    public void BackoffSchedule()
    {
        Assert.Equal([1, 2, 5, 15, 60, 300, 300], Enumerable.Range(1, 7).Select(i => (int)WriteRules.Backoff(i).TotalSeconds));
    }

    [Fact]
    public void RelUnderHandlesFullAndNormalizedPaths()
    {
        Assert.Equal(@"A\b.txt", WriteRules.RelUnder(@"C:\Users\me\Syzygy", @"C:\Users\me\Syzygy\A\b.txt"));
        Assert.Equal(@"A\b.txt", WriteRules.RelUnder(@"C:\Users\me\Syzygy", @"\users\ME\syzygy\A\b.txt"));
        Assert.Null(WriteRules.RelUnder(@"C:\Users\me\Syzygy", @"\$Recycle.Bin\S-1\x"));
        Assert.Null(WriteRules.RelUnder(@"C:\Users\me\Syzygy", @"C:\Users\me\Syzygy2\x"));
    }

    static readonly DateTime T0 = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void WordSaveIsAnEditOfTheOriginal()
    {
        var t = new SaveTracker();
        // ~WRLxxxx.tmp holds the old file; the new temp is renamed over the original name; the old one is deleted.
        Assert.True(t.NoteRename("acc", "id1", @"A\doc.docx", @"A\~WRL0001.tmp", T0, looksLikeTemp: true));
        var claim = t.TryClaim("acc", @"A\DOC.docx", T0.AddMilliseconds(40));
        Assert.Equal("id1", claim?.CloudId);
        Assert.Equal(DeleteVerdict.Ignore, t.NoteDelete("acc", "id1", @"A\~WRL0001.tmp", T0.AddMilliseconds(80)));
        Assert.Empty(t.Expire(T0.AddMinutes(5)));
        Assert.Null(t.TryClaim("acc", @"A\doc.docx", T0.AddSeconds(1))); // claimed once only
    }

    [Fact]
    public void ExcelSaveIsAnEditOfTheOriginal()
    {
        var t = new SaveTracker();
        Assert.True(WriteRules.LooksLikeSaveTemp("book.xlsx", "7F3A9C21"));
        Assert.True(t.NoteRename("acc", "id2", @"A\book.xlsx", @"A\7F3A9C21", T0, looksLikeTemp: true));
        Assert.Equal(DeleteVerdict.Defer, t.NoteDelete("acc", "id2", @"A\7F3A9C21", T0.AddMilliseconds(30))); // delete may beat the file event
        Assert.Equal("id2", t.TryClaim("acc", @"A\book.xlsx", T0.AddMilliseconds(60))?.CloudId);
        Assert.Empty(t.Expire(T0.AddMinutes(5)));
    }

    [Fact]
    public void TimeoutAppliesTheRealRename()
    {
        var t = new SaveTracker();
        t.NoteRename("acc", "id3", @"A\a.docx", @"A\~WRL9.tmp", T0, true);
        Assert.Empty(t.Expire(T0.AddSeconds(29)));
        var e = Assert.Single(t.Expire(T0.AddSeconds(31)));
        Assert.False(e.Deleted);
        Assert.Equal(@"A\~WRL9.tmp", e.TempRel);
        Assert.Null(t.TryClaim("acc", @"A\a.docx", T0.AddSeconds(32)));
    }

    [Fact]
    public void TimeoutAppliesTheRealDelete()
    {
        var t = new SaveTracker();
        t.NoteRename("acc", "id4", @"A\a.docx", @"A\00AB12CD", T0, true);
        Assert.Equal(DeleteVerdict.Defer, t.NoteDelete("acc", "id4", @"A\00AB12CD", T0.AddSeconds(1)));
        var e = Assert.Single(t.Expire(T0.AddSeconds(31)));
        Assert.True(e.Deleted);
        Assert.Equal("id4", e.CloudId);
    }

    [Fact]
    public void LateNewFileIsNotAnEdit()
    {
        var t = new SaveTracker();
        t.NoteRename("acc", "id5", @"A\a.docx", @"A\~WRL1.tmp", T0, true);
        Assert.Null(t.TryClaim("acc", @"A\a.docx", T0.AddSeconds(31)));
    }

    [Fact]
    public void OrdinaryRenameAndDeleteAreNotHeldBack()
    {
        var t = new SaveTracker();
        Assert.False(t.NoteRename("acc", "id6", @"A\a.txt", @"A\b.txt", T0, false));
        Assert.Equal(DeleteVerdict.Apply, t.NoteDelete("acc", "id6", @"A\b.txt", T0));
    }

    [Fact]
    public void ChildWaitsForParentFolderAndNewerSiblingsDoNotBlock()
    {
        var idx = new OpIndex();
        var folder = new Op(1, OpKind.Upload, @"A\new");
        var file = new Op(2, OpKind.Upload, @"A\new\f.txt");
        var other = new Op(3, OpKind.Upload, @"A\other.txt");
        foreach (var o in new[] { folder, file, other }) idx.Add(o);
        Assert.False(idx.IsBlocked(folder));
        Assert.True(idx.IsBlocked(file));
        Assert.False(idx.IsBlocked(other));
        idx.Remove(folder);
        Assert.False(idx.IsBlocked(file));
    }

    [Fact]
    public void OpsOnTheSameCloudItemRunInOrderAndMovesBlockTheirTarget()
    {
        var idx = new OpIndex();
        var move = new Op(1, OpKind.Move, @"A\a") { CloudId = "x", NewRel = @"A\b" };
        var del = new Op(2, OpKind.Delete, @"A\b") { CloudId = "x" };
        var child = new Op(3, OpKind.Upload, @"A\b\f.txt");
        foreach (var o in new[] { move, del, child }) idx.Add(o);
        Assert.True(idx.IsBlocked(del));
        Assert.True(idx.IsBlocked(child));
        Assert.False(idx.IsBlocked(move));
    }

    [Fact]
    public void FileThatWasAlreadyThere_NeverClaimsTheCloudVersion()
    {
        var row = new ItemRow("acc", "id", "root", @"A\a.txt", "a.txt", "v9", 5, false);
        Assert.Equal(Pure.UnknownVersion, Pure.Adopt(row, refreshed: false).Version);
        Assert.Equal("v9", Pure.Adopt(row, refreshed: true).Version);
        var folder = row with { IsFolder = true, Version = null };
        Assert.Equal(folder, Pure.Adopt(folder, refreshed: false));
        var doc = row with { IsNative = true, Version = null };
        Assert.Equal(doc, Pure.Adopt(doc, refreshed: false));
        // the poller still sees it as different from the cloud
        Assert.True(Pure.Plan(Pure.Adopt(row, false), row).HasFlag(Change.Content));
    }

    /// <summary>Returns the data in small pieces, like a network stream.</summary>
    sealed class Trickle(byte[] data) : MemoryStream(data)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> b, CancellationToken ct = default) => base.ReadAsync(b[..Math.Min(b.Length, 1000)], ct);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(81920)]
    [InlineData(200000)]
    public async Task SameContent_ComparesEveryByte(int size)
    {
        var a = new byte[size];
        new Random(1).NextBytes(a);
        Assert.True(await Pure.SameContentAsync(new MemoryStream(a), new Trickle(a), default));
        Assert.False(await Pure.SameContentAsync(new MemoryStream(a), new Trickle([.. a, 1]), default));
        Assert.False(await Pure.SameContentAsync(new MemoryStream([.. a, 1]), new Trickle(a), default));
        if (size == 0) return;
        var b = (byte[])a.Clone();
        b[^1] ^= 1;
        Assert.False(await Pure.SameContentAsync(new MemoryStream(a), new Trickle(b), default));
    }

    [Theory]
    [InlineData("http://nas.tail1234.ts.net:8787", true)]
    [InlineData("http://100.64.0.1:8787", true)]
    [InlineData("https://nas.tail1234.ts.net", false)]
    [InlineData("http://localhost:8787", false)]
    [InlineData("http://192.168.1.20:8787", false)]
    public void PlainHttpToTheTailnetNeedsTailscale(string url, bool needed) => Assert.Equal(needed, Pure.NeedsTailscale(new Uri(url)));
}
