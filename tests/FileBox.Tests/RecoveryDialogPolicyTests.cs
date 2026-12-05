using FileBox.Views;

namespace FileBox.Tests;

public sealed class RecoveryDialogPolicyTests
{
    [Theory]
    [InlineData(RecoveryDialogChoice.Close, false)]
    [InlineData(RecoveryDialogChoice.Restore, false)]
    [InlineData(RecoveryDialogChoice.Keep, true)]
    public void OnlyExplicitKeep_AcknowledgesAndDeletesJournal(
        RecoveryDialogChoice choice,
        bool expected)
    {
        Assert.Equal(
            expected,
            RecoveryDialogPolicy.ShouldAcknowledgeKeep(choice));
    }
}
