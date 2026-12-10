namespace LangSwitcher.Platform.Windows;

/// <summary>
/// Reads the focused element through UI Automation (ticket 070, spike 016): one <c>CUIAutomation8</c> with both timeouts
/// at 50 ms, the smallest UIA accepts, for the whole process (ADR-0032). Create, use and dispose it on one MTA thread.
/// Any call that fails, UIA's timeout included, fails the read: nothing half-read is evidence.
/// </summary>
internal sealed class UiaFocusReader : IFocusElementReader
{
    private nint _automation;

    /// <summary>Creates the client and sets its timeouts.</summary>
    /// <exception cref="InvalidOperationException">UIA could not be created, or did not take the timeouts.</exception>
    internal UiaFocusReader()
    {
        int hr = Uia.Create(out _automation);
        if (hr < 0 || _automation == 0)
        {
            throw new InvalidOperationException($"CUIAutomation8 could not be created (0x{hr:X8}).");
        }

        // Read back: UIA refuses values under 50 ms and keeps its defaults of 2 s and 20 s (spike 016).
        if (Uia.SetConnectionTimeout(_automation, Uia.TimeoutMilliseconds) < 0
            || Uia.SetTransactionTimeout(_automation, Uia.TimeoutMilliseconds) < 0
            || Uia.GetConnectionTimeout(_automation, out uint connection) < 0 || connection != Uia.TimeoutMilliseconds
            || Uia.GetTransactionTimeout(_automation, out uint transaction) < 0 || transaction != Uia.TimeoutMilliseconds)
        {
            Uia.Release(_automation);
            _automation = 0;
            throw new InvalidOperationException("UIA did not take its 50 ms timeouts.");
        }
    }

    /// <inheritdoc/>
    public FocusRead Read()
    {
        if (Uia.GetFocusedElement(_automation, out nint element) < 0 || element == 0)
        {
            return FocusRead.Failed;
        }

        nint pattern = 0;
        try
        {
            int textSelection = 0;
            if (Uia.GetRuntimeId(element, out int[] runtimeId) < 0
                || Uia.GetControlType(element, out int controlType) < 0
                || Uia.GetHasKeyboardFocus(element, out bool hasKeyboardFocus) < 0
                || Uia.GetIsPassword(element, out bool isPassword) < 0
                || Uia.GetClassName(element, out string className) < 0
                || Uia.GetTextPattern(element, out pattern) < 0
                || (pattern != 0 && Uia.GetSupportedTextSelection(pattern, out textSelection) < 0)
                || Uia.GetPropertyBoolean(element, Uia.ValueIsReadOnlyPropertyId, out bool? valueIsReadOnly) < 0
                || Uia.GetPropertyInt32(element, Uia.LegacyIAccessibleStatePropertyId, out int? legacyState) < 0)
            {
                Uia.Release(pattern);
                return FocusRead.Failed;
            }

            var facts = new FocusedElement(
                runtimeId, controlType, hasKeyboardFocus, isPassword, pattern != 0, textSelection, valueIsReadOnly, legacyState, className);
            return new FocusRead(FocusReadStatus.Read, facts, pattern);
        }
        finally
        {
            Uia.Release(element);
        }
    }

    /// <inheritdoc/>
    public void Release(FocusRead read) => Uia.Release(read.TextPattern);

    /// <summary>Releases the client.</summary>
    public void Dispose()
    {
        Uia.Release(_automation);
        _automation = 0;
    }
}
