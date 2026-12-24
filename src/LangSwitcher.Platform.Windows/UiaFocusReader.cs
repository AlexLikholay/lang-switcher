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
                || !TryGetTextPattern(element, out pattern, out bool hasCaretRange)
                || (pattern != 0 && Uia.GetSupportedTextSelection(pattern, out textSelection) < 0)
                || Uia.GetPropertyBoolean(element, Uia.ValueIsReadOnlyPropertyId, out bool? valueIsReadOnly) < 0
                || Uia.GetPropertyInt32(element, Uia.LegacyIAccessibleStatePropertyId, out int? legacyState) < 0)
            {
                return FocusRead.Failed;
            }

            var facts = new FocusedElement(
                runtimeId, controlType, hasKeyboardFocus, isPassword, pattern != 0, textSelection, valueIsReadOnly, legacyState, className,
                hasCaretRange);
            return new FocusRead(FocusReadStatus.Read, facts);
        }
        finally
        {
            Uia.Release(pattern);
            Uia.Release(element);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The focused element and its text pattern are found anew: UIA's proxy of a Win32 Edit control answers a kept
    /// element or pattern with the text it had, not the text an application set since (found in ticket 071). Then the
    /// caret range of <c>TextPattern2</c> where the element has it, else the first range of the selection, which is
    /// degenerate at the caret when nothing is selected (spike 016); its start is moved back by
    /// <paramref name="length"/> characters and the text read. A line break before the field is not the field's: Chromium's range goes on
    /// into the page (ADR-0065).
    /// </remarks>
    public CaretText ReadBeforeCaret(FocusedElement element, int length)
    {
        nint focused = 0;
        nint pattern = 0;
        nint ranges = 0;
        nint range = 0;
        nint field = 0;
        try
        {
            if (Uia.GetFocusedElement(_automation, out focused) < 0 || focused == 0 || Uia.GetRuntimeId(focused, out int[] runtimeId) < 0)
            {
                return CaretText.Failed;
            }

            if (runtimeId.Length == 0 || !runtimeId.AsSpan().SequenceEqual(element.RuntimeId))
            {
                return CaretText.OtherElement;
            }

            int hr = element.HasCaretRange ? Uia.GetTextPattern2(focused, out pattern) : Uia.GetTextPattern(focused, out pattern);
            if (hr < 0)
            {
                return CaretText.Failed;
            }

            if (pattern == 0)
            {
                return CaretText.NoRange;
            }

            if (element.HasCaretRange)
            {
                if (Uia.GetCaretRange(pattern, out range) < 0)
                {
                    return CaretText.Failed;
                }
            }
            else
            {
                if (Uia.GetSelection(pattern, out ranges) < 0)
                {
                    return CaretText.Failed;
                }

                if (ranges == 0)
                {
                    return CaretText.NoRange;
                }

                if (Uia.GetLength(ranges, out int count) < 0)
                {
                    return CaretText.Failed;
                }

                if (count == 0)
                {
                    return CaretText.NoRange;
                }

                if (Uia.GetElement(ranges, 0, out range) < 0)
                {
                    return CaretText.Failed;
                }

                if (range != 0)
                {
                    if (Uia.IsDegenerate(range, out bool degenerate) < 0)
                    {
                        return CaretText.Failed;
                    }

                    if (!degenerate)
                    {
                        return CaretText.SelectionNotEmpty;
                    }
                }
            }

            if (range == 0)
            {
                return CaretText.NoRange;
            }

            // A multiline Edit control moves over the two characters of a line break (CR LF) as over one, so the range may hold up to twice as
            // many: cut to the length asked for, its text would lack the token's last keys (ticket 120).
            if (Uia.MoveStartBack(range, length) < 0 || Uia.GetText(range, 2 * length, out string text) < 0)
            {
                return CaretText.Failed;
            }

            // Chromium, whose ranges leave the field, gives no caret range. Elsewhere the comparison would be the first of the process,
            // which can take longer than the verification has (ticket 124); here IsDegenerate made it above.
            return CaretText.Of(element.HasCaretRange ? text : CaretTextComparison.WithinField(
                text,
                length,
                startsBeforeField: () => Uia.GetDocumentRange(pattern, out field) >= 0 && field != 0
                    && Uia.StartsBefore(range, field, out bool before) >= 0 && before,
                readFromFieldStart: () => Uia.MoveStartToStartOf(range, field) >= 0 && Uia.GetText(range, 2 * length, out string own) >= 0 ? own : null));
        }
        finally
        {
            Uia.Release(field);
            Uia.Release(range);
            Uia.Release(ranges);
            Uia.Release(pattern);
            Uia.Release(focused);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The focused element and its text pattern are found anew, as for <see cref="ReadBeforeCaret"/>. The selection is
    /// one range or none: an empty range at the caret is nothing selected, more than one range is no one text.
    /// </remarks>
    public SelectionText ReadSelection(FocusedElement element, int length)
    {
        nint focused = 0;
        nint pattern = 0;
        nint ranges = 0;
        nint range = 0;
        try
        {
            if (Uia.GetFocusedElement(_automation, out focused) < 0 || focused == 0 || Uia.GetRuntimeId(focused, out int[] runtimeId) < 0)
            {
                return SelectionText.Failed;
            }

            if (runtimeId.Length == 0 || !runtimeId.AsSpan().SequenceEqual(element.RuntimeId))
            {
                return SelectionText.OtherElement;
            }

            if (Uia.GetTextPattern(focused, out pattern) < 0)
            {
                return SelectionText.Failed;
            }

            if (pattern == 0)
            {
                return SelectionText.NoRange;
            }

            if (Uia.GetSelection(pattern, out ranges) < 0)
            {
                return SelectionText.Failed;
            }

            if (ranges == 0)
            {
                return SelectionText.NoRange;
            }

            if (Uia.GetLength(ranges, out int count) < 0)
            {
                return SelectionText.Failed;
            }

            if (count == 0)
            {
                return SelectionText.Empty;
            }

            if (count > 1)
            {
                return SelectionText.MultipleRanges;
            }

            if (Uia.GetElement(ranges, 0, out range) < 0)
            {
                return SelectionText.Failed;
            }

            if (range == 0)
            {
                return SelectionText.NoRange;
            }

            if (Uia.IsDegenerate(range, out bool degenerate) < 0)
            {
                return SelectionText.Failed;
            }

            return degenerate ? SelectionText.Empty
                : Uia.GetText(range, length, out string text) < 0 ? SelectionText.Failed
                : SelectionText.Of(text);
        }
        finally
        {
            Uia.Release(range);
            Uia.Release(ranges);
            Uia.Release(pattern);
            Uia.Release(focused);
        }
    }

    /// <summary>
    /// The element's text pattern: its <c>TextPattern2</c>, which derives from it, where it has one, for the caret range
    /// (ticket 071); else its <c>TextPattern</c>; 0 when it has neither.
    /// </summary>
    private static bool TryGetTextPattern(nint element, out nint pattern, out bool hasCaretRange)
    {
        // A failed TextPattern2 query costs the caret range only, not the classification ticket 070 made without it.
        hasCaretRange = Uia.GetTextPattern2(element, out pattern) >= 0 && pattern != 0;
        if (hasCaretRange)
        {
            return true;
        }

        Uia.Release(pattern);
        return Uia.GetTextPattern(element, out pattern) >= 0;
    }

    /// <summary>Releases the client.</summary>
    public void Dispose()
    {
        Uia.Release(_automation);
        _automation = 0;
    }
}
