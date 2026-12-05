using FileBox.Models;

namespace FileBox.Services;

public interface ITransferJournalStore
{
    TransferJournal Create(TransferJournal journal);

    void Update(TransferJournal journal);

    void Delete(Guid id);

    IReadOnlyList<TransferJournal> LoadPending();
}
