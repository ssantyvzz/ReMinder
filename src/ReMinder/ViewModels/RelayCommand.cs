using System.Windows.Input;

namespace ReMinder.ViewModels;

public sealed class RelayCommand(Action execute) : ICommand
{
    // Always executable, so there is nothing to notify
    public event EventHandler? CanExecuteChanged { add { } remove { } }

    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => execute();
}
