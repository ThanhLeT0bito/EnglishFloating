using System.IO;
using NAudio.Wave;
using PteFloatingSentence.Core.Pte;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows.Tests;

[TestClass]
public class RetellStoreTests
{
    [TestMethod]
    public void KeepsWavAndRevisionSeparateFromMeetingAndDeletesOnlyThisTake()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var store = new PteStore(dir.FullName);
            var p = Catalog.Seeds[0];
            var take = new RetellTake(Guid.NewGuid(), p.Id, 1, 4, DateTimeOffset.UtcNow, "note", "", 1, 0);
            store.SaveTake(take, new byte[32000]);
            using (var wav = new WaveFileReader(store.AudioPath(take.Id)))
            {
                Assert.AreEqual(16000, wav.WaveFormat.SampleRate);
                Assert.AreEqual(1, wav.WaveFormat.Channels);
                Assert.AreEqual(16, wav.WaveFormat.BitsPerSample);
                Assert.AreEqual(32000L, wav.Length);
            }
            store.SaveShorthand("temperature = temp");
            store.UpdateTake(take with { Transcript = "spoken words" });
            Assert.AreEqual("spoken words",new PteStore(dir.FullName).Takes(p).Single().Transcript);
            Assert.AreEqual(0, store.Takes(p with { Revision = 2 }).Length);
            Assert.AreEqual(0, store.Attempts().Length);
            store.DeleteTake(take.Id);
            Assert.AreEqual(0, store.Takes(p).Length);
            Assert.IsFalse(File.Exists(store.AudioPath(take.Id)));
            Assert.AreEqual("temperature = temp",store.Shorthand());
        }
        finally { dir.Delete(true); }
    }
}
