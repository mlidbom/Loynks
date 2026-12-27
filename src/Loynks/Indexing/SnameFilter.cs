namespace Loynks.Indexing;

/// <summary>
/// Applies the rules of a <see cref="SnameFilterConfig"/> to a part of a message. A rule can depend on the text around a link,
/// also outside the part.
/// </summary>
sealed class SnameFilter(SnameFilterConfig config, string message, int partStart = 0)
{
   readonly SnameFilterConfig _config = config;
   readonly string _message = message;
   readonly int _partStart = partStart;

   public SnameFilter ForPartAt(int start) => new(_config, _message, start);

   /// <summary>Whether <paramref name="spelling"/> doesn't link to files, wherever it stands.</summary>
   public bool ExcludesFiles(string spelling) => _config.ExcludesFiles(new Word(spelling));

   /// <summary>Whether a word doesn't become <paramref name="link"/> where it stands.</summary>
   /// <param name="start">Where the link starts in the part.</param>
   /// <param name="link">The link that a word there would become.</param>
   public bool Excludes(int start, ILink link) =>
      _config.Excludes(new WordInText(_message, _partStart + start, link.Text.Length), link);
}
