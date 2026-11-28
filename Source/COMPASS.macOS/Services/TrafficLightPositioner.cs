using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Threading;
using System.Runtime.InteropServices;

namespace COMPASS.macOS.Services;

/// <summary>
/// Vertically centers the macOS window buttons (close, minimize, zoom) in the extended title bar.
/// Avalonia only reserves the title bar height, the buttons stay at the default top position,
/// so they are moved through the Objective-C runtime, like Electron's trafficLightPosition.
/// </summary>
public static class TrafficLightPositioner
{
    private const string ObjCLibrary = "/usr/lib/libobjc.A.dylib";

    private static readonly IntPtr StandardWindowButtonSelector = sel_registerName("standardWindowButton:");
    private static readonly IntPtr SuperviewSelector = sel_registerName("superview");
    private static readonly IntPtr FrameSelector = sel_registerName("frame");
    private static readonly IntPtr SetFrameSelector = sel_registerName("setFrame:");

    // NSWindowButton values of the close, minimize and zoom buttons
    private static readonly long[] WindowButtonKinds = [0, 1, 2];

    public static void Register() =>
        Window.WindowOpenedEvent.AddClassHandler<Window>(OnWindowOpened, RoutingStrategies.Direct);

    private static void OnWindowOpened(Window window, RoutedEventArgs e)
    {
        if (!window.ExtendClientAreaToDecorationsHint) return;

        CenterButtons(window);

        // AppKit puts the buttons back in their default place when it lays out the title bar again
        bool isClosed = false;
        void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
        {
            if (change.Property == Visual.BoundsProperty ||
                change.Property == Window.WindowStateProperty ||
                change.Property == Window.IsActiveProperty)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (!isClosed) CenterButtons(window);
                }, DispatcherPriority.Render);
            }
        }

        window.PropertyChanged += OnWindowPropertyChanged;
        window.Closed += (_, _) =>
        {
            isClosed = true;
            window.PropertyChanged -= OnWindowPropertyChanged;
        };
    }

    private static void CenterButtons(Window window)
    {
        try
        {
            CenterButtonsCore(window);
        }
        catch (Exception)
        {
            // Purely cosmetic, never worth taking the app down for
        }
    }

    private static void CenterButtonsCore(Window window)
    {
        if (window.TryGetPlatformHandle() is not IMacOSTopLevelPlatformHandle macHandle) return;

        IntPtr nsWindow = macHandle.NSWindow;
        if (nsWindow == IntPtr.Zero) return;

        double titleBarHeight = window.ExtendClientAreaTitleBarHeightHint;
        if (titleBarHeight <= 0 || window.WindowState == WindowState.FullScreen) return;

        IntPtr closeButton = objc_msgSend_IntPtr_Long(nsWindow, StandardWindowButtonSelector, WindowButtonKinds[0]);
        if (closeButton == IntPtr.Zero) return;

        // The buttons live in an NSTitlebarView inside an NSTitlebarContainerView spanning the top of the window
        IntPtr titleBarView = objc_msgSend_IntPtr(closeButton, SuperviewSelector);
        IntPtr titleBarContainerView = titleBarView == IntPtr.Zero ? IntPtr.Zero : objc_msgSend_IntPtr(titleBarView, SuperviewSelector);
        if (titleBarContainerView == IntPtr.Zero) return;

        // Grow the container to the full title bar height, AppKit uses a bottom-left origin
        CGRect windowFrame = GetFrame(nsWindow);
        CGRect containerFrame = GetFrame(titleBarContainerView);
        if (Math.Abs(containerFrame.Height - titleBarHeight) > 0.5)
        {
            containerFrame.Height = titleBarHeight;
            containerFrame.Y = windowFrame.Height - titleBarHeight;
            objc_msgSend_Void_CGRect(titleBarContainerView, SetFrameSelector, containerFrame);
        }

        foreach (long buttonKind in WindowButtonKinds)
        {
            IntPtr windowButton = objc_msgSend_IntPtr_Long(nsWindow, StandardWindowButtonSelector, buttonKind);
            if (windowButton == IntPtr.Zero) continue;

            CGRect buttonFrame = GetFrame(windowButton);
            double centeredY = Math.Round((titleBarHeight - buttonFrame.Height) / 2);
            if (Math.Abs(buttonFrame.Y - centeredY) > 0.5)
            {
                buttonFrame.Y = centeredY;
                objc_msgSend_Void_CGRect(windowButton, SetFrameSelector, buttonFrame);
            }
        }
    }

    private static CGRect GetFrame(IntPtr nsObject)
    {
        // Large structs are returned through objc_msgSend_stret on x64, arm64 has no such variant
        if (RuntimeInformation.ProcessArchitecture == Architecture.X64)
        {
            objc_msgSend_stret_CGRect(out CGRect frame, nsObject, FrameSelector);
            return frame;
        }
        return objc_msgSend_CGRect(nsObject, FrameSelector);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CGRect
    {
        public double X;
        public double Y;
        public double Width;
        public double Height;
    }

    [DllImport(ObjCLibrary)]
    private static extern IntPtr sel_registerName(string selectorName);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern IntPtr objc_msgSend_IntPtr(IntPtr receiver, IntPtr selector);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern IntPtr objc_msgSend_IntPtr_Long(IntPtr receiver, IntPtr selector, long argument);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern CGRect objc_msgSend_CGRect(IntPtr receiver, IntPtr selector);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend_stret")]
    private static extern void objc_msgSend_stret_CGRect(out CGRect frame, IntPtr receiver, IntPtr selector);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern void objc_msgSend_Void_CGRect(IntPtr receiver, IntPtr selector, CGRect argument);
}
