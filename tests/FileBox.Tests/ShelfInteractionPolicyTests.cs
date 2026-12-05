using System.Windows;
using FileBox.Services;

namespace FileBox.Tests;

public sealed class ShelfInteractionPolicyTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void Toggle_HidesOnlyVisibleExpandedShelf(
        bool visible,
        bool expanded,
        bool expected)
    {
        Assert.Equal(
            expected,
            ShelfInteractionPolicy.ShouldHideOnToggle(visible, expanded));
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void DragLeave_CollapsesOnlyWhenEmptyAndOutside(
        bool hasItems,
        bool pointerInside,
        bool expected)
    {
        Assert.Equal(
            expected,
            ShelfInteractionPolicy.ShouldCollapseAfterDragLeave(
                hasItems,
                pointerInside));
    }

    [Fact]
    public void BusyEnd_SchedulesCollapseOutsideWindow()
    {
        Assert.True(
            ShelfInteractionPolicy.ShouldScheduleCollapseAfterBusyChange(
                wasBusy: true,
                isBusy: false,
                pointerInsideWindow: false,
                isDraggingOver: false));
        Assert.False(
            ShelfInteractionPolicy.ShouldScheduleCollapseAfterBusyChange(
                wasBusy: true,
                isBusy: false,
                pointerInsideWindow: true,
                isDraggingOver: false));
    }

    [Theory]
    [InlineData((int)System.Windows.DragDropEffects.None, false)]
    [InlineData((int)System.Windows.DragDropEffects.Copy, true)]
    [InlineData((int)System.Windows.DragDropEffects.Move, true)]
    public void DragResult_OnlyReportsAcceptedEffects(
        int result,
        bool expected)
    {
        Assert.Equal(
            expected,
            ShelfInteractionPolicy.IsSuccessfulDrag(
                (System.Windows.DragDropEffects)result));
    }
}
