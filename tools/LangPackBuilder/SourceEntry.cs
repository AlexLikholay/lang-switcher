namespace LangPackBuilder;

/// <summary>
/// One upstream source of a source manifest (CONTEXT), as read once it passed the licence policy: what the licence ledger
/// records of it, and where and how the builder gets it.
/// </summary>
/// <param name="Name">The source, unique in its manifest, e.g. <c>Hunspell uk_UA</c>.</param>
/// <param name="Adapter">The source adapter that reads it (<see cref="SourceAdapters"/>).</param>
/// <param name="Version">The pinned version of the source.</param>
/// <param name="Files">Its downloaded files, each pinned by URL and SHA-256, in the manifest's order; at least one.</param>
/// <param name="License">The source's licence, an SPDX id of the builder's licence table without NC or ND terms.</param>
/// <param name="Attribution">The attribution the licence requires.</param>
public sealed record SourceEntry(string Name, string Adapter, string Version, IReadOnlyList<SourceFile> Files, string License, string Attribution);

/// <summary>One downloaded file of a source (ticket 045: a Hunspell source may be its <c>.aff</c> and <c>.dic</c>).</summary>
/// <param name="Url">Where it is downloaded from; HTTPS.</param>
/// <param name="Sha256">The SHA-256 of the file, 64 lower-case hex digits.</param>
public sealed record SourceFile(Uri Url, string Sha256);
