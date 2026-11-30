using System.Runtime.InteropServices;

namespace UiaSpike;

/// <summary>
/// UI Automation through COM vtables (throwaway, ticket 016). The slot numbers, ids and GUIDs come from the
/// <c>UIAutomationClient</c> type library in <c>UIAutomationCore.dll</c> (dumped on the dev machine, Windows 11 26H2):
/// slot 0–2 are <c>IUnknown</c>. Every interface pointer handed out belongs to the caller, who releases it.
/// </summary>
internal static unsafe class Uia
{
    internal static readonly Guid ClassCuiAutomation8 = new("e22ad333-b25f-460c-83d0-0581107395c9");
    internal static readonly Guid InterfaceAutomation2 = new("34723aff-0c9d-49d0-9896-7ab52df8cd8a");
    internal static readonly Guid InterfaceTextPattern = new("32eba289-3583-42c9-9c59-3b6d9a1e9b6a");
    internal static readonly Guid InterfaceTextPattern2 = new("506a921a-fcc9-409f-b23b-37eb74106872");

    internal const int ValuePatternId = 10002;
    internal const int TextPatternId = 10014;
    internal const int LegacyIAccessiblePatternId = 10018;
    internal const int TextPattern2Id = 10024;

    internal const int ValueIsReadOnlyPropertyId = 30046;
    internal const int LegacyIAccessibleRolePropertyId = 30095;
    internal const int LegacyIAccessibleStatePropertyId = 30096;

    /// <summary>MSAA <c>STATE_SYSTEM_PROTECTED</c>: the object is a password field.</summary>
    internal const int StateSystemProtected = 0x20000000;

    internal const int EndpointStart = 0;
    internal const int UnitCharacter = 0;

    /// <summary><c>UIA_E_TIMEOUT</c>: the provider did not answer within the connection or transaction timeout.</summary>
    internal const int ErrorTimeout = unchecked((int)0x80131505);

    internal const int EditControlType = 50004;
    internal const int DocumentControlType = 50030;

    // IUIAutomationElement getters (slot numbers).
    internal const int ElementProcessId = 20;
    internal const int ElementControlType = 21;
    internal const int ElementHasKeyboardFocus = 26;
    internal const int ElementIsKeyboardFocusable = 27;
    internal const int ElementAutomationId = 29;
    internal const int ElementClassName = 30;
    internal const int ElementIsPassword = 35;
    internal const int ElementFrameworkId = 40;

    private static void* Slot(nint instance, int slot) => (*(void***)instance)[slot];

    internal static void Release(nint instance)
    {
        if (instance != 0)
        {
            _ = Marshal.Release(instance);
        }
    }

    /// <summary><c>CUIAutomation8</c> as <c>IUIAutomation2</c>.</summary>
    internal static int Create(out nint automation) =>
        Native.CoCreateInstance(ClassCuiAutomation8, 0, Native.ClassContextInprocServer, InterfaceAutomation2, out automation);

    // IUIAutomation

    internal static int ElementFromHandle(nint automation, nint window, out nint element)
    {
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Slot(automation, 6))(automation, window, &result);
        element = result;
        return hr;
    }

    internal static int GetFocusedElement(nint automation, out nint element)
    {
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(automation, 8))(automation, &result);
        element = result;
        return hr;
    }

    // IUIAutomation2

    internal static uint GetConnectionTimeout(nint automation) => GetUInt32(automation, 60);

    internal static int SetConnectionTimeout(nint automation, uint milliseconds) =>
        ((delegate* unmanaged[Stdcall]<nint, uint, int>)Slot(automation, 61))(automation, milliseconds);

    internal static uint GetTransactionTimeout(nint automation) => GetUInt32(automation, 62);

    internal static int SetTransactionTimeout(nint automation, uint milliseconds) =>
        ((delegate* unmanaged[Stdcall]<nint, uint, int>)Slot(automation, 63))(automation, milliseconds);

    private static uint GetUInt32(nint instance, int slot)
    {
        uint value = 0;
        _ = ((delegate* unmanaged[Stdcall]<nint, uint*, int>)Slot(instance, slot))(instance, &value);
        return value;
    }

    // IUIAutomationElement

    /// <summary>The number of ints in the element's runtime id (0 when it has none).</summary>
    internal static int GetRuntimeIdLength(nint element, out int length)
    {
        nint array = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(element, 4))(element, &array);
        length = 0;
        if (hr >= 0 && array != 0)
        {
            _ = Native.SafeArrayGetLBound(array, 1, out int lower);
            _ = Native.SafeArrayGetUBound(array, 1, out int upper);
            length = upper - lower + 1;
            _ = Native.SafeArrayDestroy(array);
        }

        return hr;
    }

    internal static int GetPropertyInt32(nint element, int propertyId, out int? value)
    {
        Native.Variant variant = default;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, Native.Variant*, int>)Slot(element, 10))(element, propertyId, &variant);
        value = hr >= 0 && variant.Type == 3 ? variant.Int32 : null; // VT_I4
        _ = Native.VariantClear(&variant);
        return hr;
    }

    internal static int GetPropertyBoolean(nint element, int propertyId, out bool? value)
    {
        Native.Variant variant = default;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, Native.Variant*, int>)Slot(element, 10))(element, propertyId, &variant);
        value = hr >= 0 && variant.Type == 11 ? unchecked((short)variant.Int32) != 0 : null; // VT_BOOL: VARIANT_BOOL in the low 16 bits
        _ = Native.VariantClear(&variant);
        return hr;
    }

    internal static int GetCurrentPatternAs(nint element, int patternId, Guid interfaceId, out nint pattern)
    {
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, Guid*, nint*, int>)Slot(element, 14))(element, patternId, &interfaceId, &result);
        pattern = result;
        return hr;
    }

    internal static int GetCurrentPattern(nint element, int patternId, out nint pattern)
    {
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, nint*, int>)Slot(element, 16))(element, patternId, &result);
        pattern = result;
        return hr;
    }

    internal static int GetInt32(nint element, int slot, out int value)
    {
        int result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int*, int>)Slot(element, slot))(element, &result);
        value = result;
        return hr;
    }

    internal static int GetString(nint element, int slot, out string? value)
    {
        nint text = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(element, slot))(element, &text);
        value = text != 0 ? Marshal.PtrToStringBSTR(text) : null;
        Marshal.FreeBSTR(text);
        return hr;
    }

    internal static int GetNativeWindowHandle(nint element, out nint window)
    {
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(element, 36))(element, &result);
        window = result;
        return hr;
    }

    // IUIAutomationTextPattern (IUIAutomationTextPattern2 derives from it)

    internal static int GetSelection(nint textPattern, out nint ranges)
    {
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(textPattern, 5))(textPattern, &result);
        ranges = result;
        return hr;
    }

    internal static int GetSupportedTextSelection(nint textPattern, out int value) => GetInt32(textPattern, 8, out value);

    // IUIAutomationTextPattern2

    internal static int GetCaretRange(nint textPattern2, out bool isActive, out nint range)
    {
        int active = 0;
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int*, nint*, int>)Slot(textPattern2, 10))(textPattern2, &active, &result);
        isActive = active != 0;
        range = result;
        return hr;
    }

    // IUIAutomationTextRangeArray

    internal static int GetLength(nint ranges, out int length) => GetInt32(ranges, 3, out length);

    internal static int GetElement(nint ranges, int index, out nint range)
    {
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, nint*, int>)Slot(ranges, 4))(ranges, index, &result);
        range = result;
        return hr;
    }

    // IUIAutomationTextRange

    internal static int GetText(nint range, int maxLength, out string? text)
    {
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, nint*, int>)Slot(range, 12))(range, maxLength, &result);
        text = result != 0 ? Marshal.PtrToStringBSTR(result) : null;
        Marshal.FreeBSTR(result);
        return hr;
    }

    internal static int MoveEndpointByUnit(nint range, int endpoint, int unit, int count, out int moved)
    {
        int result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, int, int, int*, int>)Slot(range, 14))(range, endpoint, unit, count, &result);
        moved = result;
        return hr;
    }

    internal static int Select(nint range) => ((delegate* unmanaged[Stdcall]<nint, int>)Slot(range, 16))(range);
}
