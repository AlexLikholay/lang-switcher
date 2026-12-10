using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// UI Automation through COM vtables (ticket 070), AOT-compatible: no built-in COM interop. The slots, ids and GUIDs come
/// from the <c>UIAutomationClient</c> type library in <c>UIAutomationCore.dll</c> (spike 016's report); slots 0–2 are
/// <c>IUnknown</c>. Every interface pointer handed out belongs to the caller, who releases it with <see cref="Release"/>.
/// </summary>
internal static unsafe class Uia
{
    internal const int TextPatternId = 10014;
    internal const int ValueIsReadOnlyPropertyId = 30046;
    internal const int LegacyIAccessibleStatePropertyId = 30096;

    /// <summary><c>UIA_EditControlTypeId</c>.</summary>
    internal const int EditControlType = 50004;

    /// <summary><c>UIA_DocumentControlTypeId</c>.</summary>
    internal const int DocumentControlType = 50030;

    /// <summary><c>UIA_PaneControlTypeId</c>.</summary>
    internal const int PaneControlType = 50033;

    /// <summary><c>UIA_E_TIMEOUT</c>: the provider did not answer within the connection or transaction timeout.</summary>
    internal const int ErrorTimeout = unchecked((int)0x80131505);

    /// <summary>The timeouts the client sets: the smallest UIA accepts, for the whole process (ADR-0032).</summary>
    internal const uint TimeoutMilliseconds = 50;

    private const ushort VariantInt32 = 3;
    private const ushort VariantBoolean = 11;

    // IUIAutomationElement getters (slots).
    private const int ElementControlType = 21;
    private const int ElementHasKeyboardFocus = 26;
    private const int ElementClassName = 30;
    private const int ElementIsPassword = 35;

    private static readonly Guid _classCuiAutomation8 = new("e22ad333-b25f-460c-83d0-0581107395c9");
    private static readonly Guid _interfaceAutomation2 = new("34723aff-0c9d-49d0-9896-7ab52df8cd8a");
    private static readonly Guid _interfaceTextPattern = new("32eba289-3583-42c9-9c59-3b6d9a1e9b6a");

    internal static void Release(nint instance)
    {
        if (instance != 0)
        {
            _ = Marshal.Release(instance);
        }
    }

    /// <summary><c>CUIAutomation8</c> as <c>IUIAutomation2</c>; call on an MTA thread.</summary>
    internal static int Create(out nint automation)
    {
        Guid classId = _classCuiAutomation8;
        Guid interfaceId = _interfaceAutomation2;
        nint result = 0;
        int hr = NativeMethods.CoCreateInstance(&classId, 0, NativeMethods.ClassContextInprocServer, &interfaceId, &result);
        automation = result;
        return hr;
    }

    // IUIAutomation

    internal static int GetFocusedElement(nint automation, out nint element)
    {
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(automation, 8))(automation, &result);
        element = result;
        return hr;
    }

    // IUIAutomation2

    internal static int GetConnectionTimeout(nint automation, out uint milliseconds) => GetUInt32(automation, 60, out milliseconds);

    internal static int SetConnectionTimeout(nint automation, uint milliseconds) =>
        ((delegate* unmanaged[Stdcall]<nint, uint, int>)Slot(automation, 61))(automation, milliseconds);

    internal static int GetTransactionTimeout(nint automation, out uint milliseconds) => GetUInt32(automation, 62, out milliseconds);

    internal static int SetTransactionTimeout(nint automation, uint milliseconds) =>
        ((delegate* unmanaged[Stdcall]<nint, uint, int>)Slot(automation, 63))(automation, milliseconds);

    // IUIAutomationElement

    /// <summary>The element's runtime id: empty when it has none.</summary>
    internal static int GetRuntimeId(nint element, out int[] runtimeId)
    {
        nint array = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(element, 4))(element, &array);
        runtimeId = [];
        if (hr < 0 || array == 0)
        {
            return hr;
        }

        try
        {
            int lower = 0;
            int upper = -1;
            void* data = null;
            if (NativeMethods.SafeArrayGetLBound(array, 1, &lower) >= 0
                && NativeMethods.SafeArrayGetUBound(array, 1, &upper) >= 0
                && upper >= lower
                && NativeMethods.SafeArrayAccessData(array, &data) >= 0)
            {
                runtimeId = new ReadOnlySpan<int>(data, upper - lower + 1).ToArray();
                _ = NativeMethods.SafeArrayUnaccessData(array);
            }
        }
        finally
        {
            _ = NativeMethods.SafeArrayDestroy(array);
        }

        return hr;
    }

    internal static int GetControlType(nint element, out int value) => GetInt32(element, ElementControlType, out value);

    internal static int GetHasKeyboardFocus(nint element, out bool value) => GetBoolean(element, ElementHasKeyboardFocus, out value);

    internal static int GetIsPassword(nint element, out bool value) => GetBoolean(element, ElementIsPassword, out value);

    internal static int GetClassName(nint element, out string value)
    {
        nint text = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(element, ElementClassName))(element, &text);
        value = text != 0 ? Marshal.PtrToStringBSTR(text) : string.Empty;
        Marshal.FreeBSTR(text);
        return hr;
    }

    /// <summary>A Boolean property; <see langword="null"/> when the element does not support it (UIA's "not supported" value).</summary>
    internal static int GetPropertyBoolean(nint element, int propertyId, out bool? value)
    {
        NativeMethods.Variant variant = default;
        int hr = GetPropertyValue(element, propertyId, &variant);
        value = hr >= 0 && variant.Type == VariantBoolean ? variant.Boolean != 0 : null;
        _ = NativeMethods.VariantClear(&variant);
        return hr;
    }

    /// <summary>An integer property; <see langword="null"/> when the element does not support it.</summary>
    internal static int GetPropertyInt32(nint element, int propertyId, out int? value)
    {
        NativeMethods.Variant variant = default;
        int hr = GetPropertyValue(element, propertyId, &variant);
        value = hr >= 0 && variant.Type == VariantInt32 ? variant.Int32 : null;
        _ = NativeMethods.VariantClear(&variant);
        return hr;
    }

    /// <summary>The element's text pattern (<c>IUIAutomationTextPattern</c>); 0 with success when it has none.</summary>
    internal static int GetTextPattern(nint element, out nint pattern)
    {
        Guid interfaceId = _interfaceTextPattern;
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, Guid*, nint*, int>)Slot(element, 14))(element, TextPatternId, &interfaceId, &result);
        pattern = result;
        return hr;
    }

    // IUIAutomationTextPattern

    /// <summary><c>SupportedTextSelection</c>: 0 none, 1 single, 2 multiple.</summary>
    internal static int GetSupportedTextSelection(nint textPattern, out int value) => GetInt32(textPattern, 8, out value);

    private static void* Slot(nint instance, int slot) => (*(void***)instance)[slot];

    private static int GetPropertyValue(nint element, int propertyId, NativeMethods.Variant* variant) =>
        ((delegate* unmanaged[Stdcall]<nint, int, NativeMethods.Variant*, int>)Slot(element, 10))(element, propertyId, variant);

    private static int GetUInt32(nint instance, int slot, out uint value)
    {
        uint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, uint*, int>)Slot(instance, slot))(instance, &result);
        value = result;
        return hr;
    }

    private static int GetInt32(nint instance, int slot, out int value)
    {
        int result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int*, int>)Slot(instance, slot))(instance, &result);
        value = result;
        return hr;
    }

    private static int GetBoolean(nint instance, int slot, out bool value)
    {
        int result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int*, int>)Slot(instance, slot))(instance, &result);
        value = result != 0;
        return hr;
    }
}
