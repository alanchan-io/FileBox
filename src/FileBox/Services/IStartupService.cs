namespace FileBox.Services;

public interface IStartupService
{
    bool HasRegistration();

    bool IsEnabled();

    void SetEnabled(bool enabled);
}
