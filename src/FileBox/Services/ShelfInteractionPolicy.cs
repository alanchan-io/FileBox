using System.Windows;

namespace FileBox.Services;

public static class ShelfInteractionPolicy
{
    public static bool ShouldHideOnToggle(
        bool isVisible,
        bool isExpanded)
    {
        return isVisible && isExpanded;
    }

    public static bool ShouldCollapseAfterDragLeave(
        bool hasItems,
        bool pointerInsideWindow)
    {
        return !pointerInsideWindow && !hasItems;
    }

    public static bool ShouldScheduleCollapseAfterBusyChange(
        bool wasBusy,
        bool isBusy,
        bool pointerInsideWindow,
        bool isDraggingOver)
    {
        return wasBusy &&
               !isBusy &&
               !pointerInsideWindow &&
               !isDraggingOver;
    }

    public static bool IsSuccessfulDrag(DragDropEffects result)
    {
        return result != DragDropEffects.None;
    }
}
