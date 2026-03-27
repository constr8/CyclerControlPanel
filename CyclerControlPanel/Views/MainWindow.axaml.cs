using System;
using Avalonia.Controls;
using CyclerControlPanel.ViewModels;

namespace CyclerControlPanel.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void PortsSelector_OnDropDownOpened(object? sender, EventArgs e)
    {
        var vm =  (MainWindowViewModel)DataContext!;
        vm.UpdatePortList();
    }

    private void ScrollViewerReceived_OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        var scrollViewer = sender as ScrollViewer;
        scrollViewer?.ScrollToEnd();
    }
}