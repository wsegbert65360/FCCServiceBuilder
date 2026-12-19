namespace ServiceBuilder.Core.Output;

/// <summary>One item to write into a Church Display playlist.</summary>
/// <param name="FullPath">Absolute path of a media file (image, video or audio).</param>
/// <param name="Volume">0.0 to 1.0.</param>
public sealed record PlaylistEntry(string FullPath, double Volume = 1.0);
