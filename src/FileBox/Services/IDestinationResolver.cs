namespace FileBox.Services;

public interface IDestinationResolver
{
    string? CaptureForegroundBeforeShelf();

    void ClearActivationCapture();

    string? ResolveDestination(string? preferredFolder = null);

    string? ChooseFolder(string? initialFolder = null);
}
