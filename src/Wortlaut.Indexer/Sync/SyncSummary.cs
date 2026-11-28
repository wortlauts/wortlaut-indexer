namespace Wortlaut.Indexer.Sync;

public sealed class SyncSummary
{
    public int ProtocolsChecked { get; private set; }

    public int ProtocolsFailed { get; private set; }

    public int SpeechesAdded { get; private set; }

    public int SpeechesUpdated { get; private set; }

    public int SpeechesRemoved { get; private set; }

    public int SpeechesWritten => SpeechesAdded + SpeechesUpdated;

    public bool Succeeded => ProtocolsFailed == 0;

    public void Add(SyncStepResult step)
    {
        ProtocolsChecked++;
        if (step.Import is not { } import)
        {
            ProtocolsFailed++;
            return;
        }

        SpeechesAdded += import.AddedCount;
        SpeechesUpdated += import.UpdatedCount;
        SpeechesRemoved += import.RemovedCount;
    }

    public override string ToString() =>
        $"Done: {ProtocolsChecked} protocols checked, {SpeechesWritten} speeches written " +
        $"({SpeechesAdded} new, {SpeechesUpdated} updated), {SpeechesRemoved} removed, {ProtocolsFailed} failed";
}
