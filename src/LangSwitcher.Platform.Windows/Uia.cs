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
    internal const int TextPattern2Id = 10024;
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

    // TextPatternRangeEndpoint and TextUnit.
    private const int EndpointStart = 0;
    private const int EndpointEnd = 1;
    private const int UnitCharacter = 0;

    // IUIAutomationElement getters (slots).
    private const int ElementControlType = 21;
    private const int ElementHasKeyboardFocus = 26;
    private const int ElementClassName = 30;
    private const int ElementIsPassword = 35;

    private static readonly Guid _classCuiAutomation8 = new("e22ad333-b25f-460c-83d0-0581107395c9");
    private static readonly Guid _interfaceAutomation2 = new("34723aff-0c9d-49d0-9896-7ab52df8cd8a");
    private static readonly Guid _interfaceTextPattern = new("32eba289-3583-42c9-9c59-3b6d9a1e9b6a");
    private static readonly Guid _interfaceTextPattern2 = new("506a921a-fcc9-409f-b23b-37eb74106872");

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

    /// <summary>A Boolean property; <see langword="null"/> when the element does not support it (UIA's "not supported" value, not its default).</summary>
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
    internal static int GetTextPattern(nint element, out nint pattern) => GetPattern(element, TextPatternId, _interfaceTextPattern, out pattern);

    /// <summary>
    /// The element's <c>IUIAutomationTextPattern2</c>, which derives from the text pattern and adds the caret range; 0
    /// with success when it has none (Chromium, spike 016).
    /// </summary>
    internal static int GetTextPattern2(nint element, out nint pattern) => GetPattern(element, TextPattern2Id, _interfaceTextPattern2, out pattern);

    // IUIAutomationTextPattern

    /// <summary><c>SupportedTextSelection</c>: 0 none, 1 single, 2 multiple.</summary>
    internal static int GetSupportedTextSelection(nint textPattern, out int value) => GetInt32(textPattern, 8, out value);

    /// <summary>The selection's ranges (<c>IUIAutomationTextRangeArray</c>); at the caret, one degenerate range.</summary>
    internal static int GetSelection(nint textPattern, out nint ranges) => GetPointer(textPattern, 5, out ranges);

    /// <summary>The range of the element's own text; in Chromium a range moved past its ends goes on into the page (ADR-0065).</summary>
    internal static int GetDocumentRange(nint textPattern, out nint range) => GetPointer(textPattern, 7, out range);

    // IUIAutomationTextPattern2

    /// <summary>The degenerate range at the caret.</summary>
    internal static int GetCaretRange(nint textPattern2, out nint range)
    {
        int isActive = 0;
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int*, nint*, int>)Slot(textPattern2, 10))(textPattern2, &isActive, &result);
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

    /// <summary>Whether the range is empty: its start compared with its end.</summary>
    internal static int IsDegenerate(nint range, out bool degenerate)
    {
        int comparison = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, nint, int, int*, int>)Slot(range, 5))(range, EndpointStart, range, EndpointEnd, &comparison);
        degenerate = comparison == 0;
        return hr;
    }

    /// <summary>At most <paramref name="maxLength"/> characters of the range's text.</summary>
    internal static int GetText(nint range, int maxLength, out string text)
    {
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, nint*, int>)Slot(range, 12))(range, maxLength, &result);
        text = result != 0 ? Marshal.PtrToStringBSTR(result) : string.Empty;
        Marshal.FreeBSTR(result);
        return hr;
    }

    /// <summary>Moves the range's start back by <paramref name="characters"/> characters, fewer at the start of the text.</summary>
    internal static int MoveStartBack(nint range, int characters)
    {
        int moved = 0;
        return ((delegate* unmanaged[Stdcall]<nint, int, int, int, int*, int>)Slot(range, 14))(range, EndpointStart, UnitCharacter, -characters, &moved);
    }

    /// <summary>Whether the range starts before another one of the same element does.</summary>
    internal static int StartsBefore(nint range, nint other, out bool before)
    {
        int comparison = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, nint, int, int*, int>)Slot(range, 5))(range, EndpointStart, other, EndpointStart, &comparison);
        before = comparison < 0;
        return hr;
    }

    /// <summary>Moves the range's start to the start of another one.</summary>
    internal static int MoveStartToStartOf(nint range, nint other) =>
        ((delegate* unmanaged[Stdcall]<nint, int, nint, int, int>)Slot(range, 15))(range, EndpointStart, other, EndpointStart);

    private static void* Slot(nint instance, int slot) => (*(void***)instance)[slot];

    private static int GetPattern(nint element, int patternId, Guid interfaceId, out nint pattern)
    {
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, int, Guid*, nint*, int>)Slot(element, 14))(element, patternId, &interfaceId, &result);
        pattern = result;
        return hr;
    }

    private static int GetPointer(nint instance, int slot, out nint value)
    {
        nint result = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(instance, slot))(instance, &result);
        value = result;
        return hr;
    }

    /// <summary>
    /// <c>GetCurrentPropertyValueEx</c> with <c>ignoreDefaultValue</c>: a property the element does not support is UIA's
    /// "not supported" value, not the property's default. Without it, an element without the value pattern reads
    /// <c>ValueIsReadOnly</c> as its default, true (found in ticket 071: Word's document).
    /// </summary>
    private static int GetPropertyValue(nint element, int propertyId, NativeMethods.Variant* variant) =>
        ((delegate* unmanaged[Stdcall]<nint, int, int, NativeMethods.Variant*, int>)Slot(element, 11))(element, propertyId, 1, variant);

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
