# Fix Plan: WebView2 Black Screen Issue in Revit Add-in

## Problem Analysis

When opening the Revit add-in, the WebView2 control shows a black screen that requires manual refresh before the UI becomes visible. This affects the user experience every time the add-in is launched.

### Root Cause Identified

The issue is in `ScanToBIM-Studio/src/ScanToBIMStudio/Views/ScanToBimStudioWindow.xaml.cs`:

1. **Initial blank detection triggers unnecessary reload** (lines 315-332): After navigating to the Studio UI, the code checks if the document appears blank and automatically calls `Reload()`. This can cause:
   - A race condition where React hasn't finished hydrating
   - The reload may fail silently in the Revit context
   - Users see a black screen until they manually refresh

2. **Window visibility timing** (lines 96-108, 458-469): The `WaitForWindowVisibilityAsync` and `EnsureVisibleBeforeNavigationAsync` may not work correctly within Revit's modal dialog context, causing the control to initialize before it's properly displayed.

3. **RecoveryPanel overlap** (MainWindow.xaml line 20): The recovery panel has `Visibility="Visible"` and dark background `#0A0F0F` which matches the window background. When WebView2 fails to render properly, users see what appears to be a black screen.

### Key Code Path

```
OnLoaded → WaitForWindowVisibilityAsync → InitializeStudioAsync
  → Navigate to bootstrap test page (NavigateToString)
  → NavigationCompleted → Navigate to Studio UI
  → NavigationCompleted (again) → Check if blank → Reload if blank
  → Hide RecoveryPanel and publish services
```

The blank detection at line 323-332 uses `IsDocumentAppearsBlankAsync()` which checks:
- `body.innerText.trim()` - empty text
- `root.children.length` - no React-rendered content
- `body.children.length <= 1` - only the root div

This check runs after `document.readyState === "complete"` but React may still be hydrating asynchronously.

## Fix Strategy

### 1. Remove or delay the automatic reload logic
The `_startupReloadAttempted` automatic reload is problematic. Instead, let the UI hydrate naturally and only show the recovery panel with a manual retry button if initialization truly fails.

### 2. Improve window visibility detection for Revit context
Revit's modal dialogs have different activation behavior. The WPF window's `IsVisible` property may not accurately reflect when the control is ready.

### 3. Add explicit WebView2 control visibility check
Before navigating, ensure the WebView2 control is properly measured and arranged in the visual tree.

### 4. Extend blank detection delay for React hydration
React/Vite dev server may take longer to hydrate. Increase the wait time or add a hydration completion signal from the React app.

## Implementation Tasks

1. **Modify `ScanToBimStudioWindow.xaml.cs`**:
   - Remove or significantly delay the automatic `Reload()` call on blank detection
   - Add `VisibilityChanged` event handling to detect when window actually becomes visible
   - Ensure WebView2 control is in visual tree before navigation

2. **Modify `ScanToBimStudioWindow.xaml`**:
   - The RecoveryPanel already has a Retry button visible on error - this is correct
   - Ensure the panel background contrasts with the window to show it's in error state

3. **Modify React UI (`main.tsx`)**:
   - Add a hydration complete signal that WebView2 can detect
   - Dispatch a custom event when React has fully rendered

4. **Add logging for black screen debugging**:
   - Add trace points to understand when/why the black screen occurs
   - Log the state of WebView2 control, document ready state, and React root

## Files to Modify

| File | Change |
|------|--------|
| `ScanToBIM-Studio/src/ScanToBIMStudio/Views/ScanToBimStudioWindow.xaml.cs` | Remove automatic reload, improve visibility timing |
| `ScanToBim.Studio.Ui/src/main.tsx` | Add hydration complete event |

## Testing Approach

1. Build the solution and run in Revit
2. Verify the add-in opens without black screen
3. Verify the Retry button still works if there's a genuine error
4. Test both packaged UI and developer server modes