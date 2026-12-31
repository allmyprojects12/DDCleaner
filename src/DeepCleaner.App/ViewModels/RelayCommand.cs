using System.Windows.Input;

namespace DeepCleaner.App.ViewModels;

/// <summary>أمر بسيط لتنفيذ مهمة غير متزامنة من الواجهة (MVVM Command Binding).</summary>
public sealed class RelayCommand(Func<Task> execute) : ICommand
{
    // ملحوظة: وصولات فارغة تمنع تحذير CS0067 (الحدث لا يُستخدم) تحت TreatWarningsAsErrors.
    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public async void Execute(object? parameter) => await execute();
}
