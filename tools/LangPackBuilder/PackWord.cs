namespace LangPackBuilder;

/// <summary>A word form of a pack after the frequency join: its lexicon frequency class and its character-model weight.</summary>
/// <param name="Form">The form, canonical (apostrophes as U+0027).</param>
/// <param name="FrequencyClass">Its quantized frequency class in the lexicon (higher is more frequent).</param>
/// <param name="Weight">Its weight in the character model's training list; positive and finite.</param>
public sealed record PackWord(string Form, byte FrequencyClass, double Weight);
