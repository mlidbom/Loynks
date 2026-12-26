namespace Loynks.Indexing;

/// <summary>Applies the rules to links in a part of a message. A rule can depend on the text around a link, also outside the part.</summary>
sealed class SnameFilter(SnameFilterConfig config, string message, int partStart = 0)
{
   readonly SnameFilterConfig _config = config;
   readonly string _message = message;
   readonly int _partStart = partStart;

   public SnameFilter ForPartAt(int start) => new(_config, _message, start);

   /// <param name="start">Where the link starts in the part.</param>
   /// <param name="link">Never excluded if it leads to a file.</param>
   public bool Excludes(int start, ILink link) =>
      _config.Excludes(new WordInText(_message, _partStart + start, link.Text.Length)) && !link.Kinds.Any(it => it is LinkKind.File);
}
