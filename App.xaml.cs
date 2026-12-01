using System.Configuration;
using System.Data;
using System.Windows;

namespace photoboothC;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    internal PrintJobWorker? PrintWorker { get; init; }
}

