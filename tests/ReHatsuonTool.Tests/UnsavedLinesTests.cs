using ReHatsuonTool.Models;
using ReHatsuonTool.ViewModels;
using Xunit;

namespace ReHatsuonTool.Tests;

/// <summary>
/// The close prompt is driven by AddLinesViewModel.HasUnsavedLines, so these cases define when
/// the user is asked before the window closes.
/// </summary>
public sealed class UnsavedLinesTests
{
    private static AddLinesViewModel CreateTable()
    {
        // AppConfig's constructor does no I/O; only Load()/Save() touch the real config file.
        var vm = new AddLinesViewModel(new AppConfig());
        vm.AddNewLine();
        return vm;
    }

    [Fact]
    public void EmptyTableHasNothingToLose()
    {
        var vm = CreateTable();

        Assert.False(vm.HasUnsavedLines);
    }

    [Fact]
    public void WhitespaceOnlyTextIsNotWork()
    {
        var vm = CreateTable();
        vm.Lines[0].Text = "  \t ";

        Assert.False(vm.HasUnsavedLines);
    }

    [Fact]
    public void TypedTextCountsAsUnsaved()
    {
        var vm = CreateTable();
        vm.Lines[0].Text = "你好，世界";

        Assert.True(vm.HasUnsavedLines);
    }

    [Fact]
    public void AutoAppendedTrailingRowDoesNotCountOnItsOwn()
    {
        var vm = CreateTable();
        vm.Lines[0].Text = "你好";

        // Typing on the last row appends a fresh empty row for the next line.
        Assert.Equal(2, vm.Lines.Count);
        Assert.All(vm.Lines.Skip(1), line => Assert.True(string.IsNullOrWhiteSpace(line.Text)));
        Assert.True(vm.HasUnsavedLines);
    }

    [Fact]
    public void ClearingTheTextAgainLeavesNothingUnsaved()
    {
        var vm = CreateTable();
        vm.Lines[0].Text = "你好";
        vm.Lines[0].Text = string.Empty;

        Assert.False(vm.HasUnsavedLines);
    }

    [Fact]
    public void DeletingTheTypedRowLeavesNothingUnsaved()
    {
        var vm = CreateTable();
        vm.Lines[0].Text = "你好";
        vm.DeleteLine(vm.Lines[0]);

        Assert.False(vm.HasUnsavedLines);
    }

    [Fact]
    public void HasUnsavedLinesIsIndependentOfCharacterSelection()
    {
        // A line without a resolved character is invalid but would still be lost on close.
        var vm = CreateTable();
        vm.Lines[0].Text = "未选角色的台词";

        Assert.False(vm.HasValidLines);
        Assert.True(vm.HasUnsavedLines);
    }
}
