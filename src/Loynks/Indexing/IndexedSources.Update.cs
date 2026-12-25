namespace Loynks.Indexing;

sealed partial class IndexedSources
{
   /// <summary>
   /// Accumulates the changes of one update. Path lookups see earlier renames among them, but the
   /// symbol lookup only needs the difference between the original and the final files.
   /// </summary>
   internal sealed class Update(IndexedSources original)
   {
      readonly IndexedSources _original = original;
      SourceFiles _sources = original.Sources;
      FileLookup _files = original._files;
      Checkouts _checkouts = original.Checkouts;
      IReadOnlyList<IndexingIssue> _issues = original.Issues;
      HashSet<string>? _changedPaths;

      public CSharpDeclarations? At(string path) => _sources.At(path);

      public IEnumerable<string> SpellingsOf(string path) => _files.SpellingsOf(path);

      public void ReplaceFolders(ChangedFolders changes, SourceFiles current, Checkouts checkouts,
                                 IReadOnlyList<IndexingIssue> issues)
      {
         // Creating an ignored build folder leaves nothing to add or remove.
         if (current.IsEmpty && issues.Count == 0 && _issues.Count == 0 &&
             changes.Roots.All(it => !_sources.CoversFolder(it) && At(it) == null)) return;

         _issues = _issues.Where(it => !changes.Covers(it.Path)).Concat(issues).ToList().AsReadOnly();
         var replaced = _checkouts.Replacing(changes, checkouts);
         if (!_checkouts.Matches(replaced))
         {
            _checkouts = replaced;
            _sources = _sources.Replacing(changes, current);
            _files = new FileLookup(_sources.Paths);
            return;
         }

         foreach (var path in _sources.Paths)
            if (changes.Covers(path) && current.At(path) == null) SetContents(path, null);

         foreach (var path in current.Paths) SetContents(path, current.At(path));
         _sources = _sources.WithFolders(changes, current);
      }

      public void AddCheckout(string root, string repositoryPath) => _checkouts = _checkouts.With(root, repositoryPath);

      public void SetFile(string path, CSharpDeclarations? declarations, IndexingIssue? issue = null)
      {
         SetContents(path, declarations);
         if (issue == null && _issues.Count == 0) return;

         var remaining = _issues.Where(it => it.Path != path).ToList();
         if (issue != null) remaining.Add(issue);
         _issues = remaining.AsReadOnly();
      }

      void SetContents(string path, CSharpDeclarations? declarations)
      {
         var before = At(path);
         if (before == declarations) return;

         if (declarations == null) _files = _files.Removing(path);
         else if (before == null) _files = _files.Adding(path);

         _sources = _sources.WithEdit(path, declarations);
         if (before?.Declarations.Count > 0 || declarations?.Declarations.Count > 0)
            (_changedPaths ??= new(StringComparer.Ordinal)).Add(path);
      }

      public IndexedSources Complete()
      {
         if (_sources == _original.Sources && _checkouts == _original.Checkouts && ReferenceEquals(_issues, _original.Issues)) return _original;
         return new IndexedSources(_sources, _files, UpdatedSymbols(), _checkouts, _issues);
      }

      SymbolLookup UpdatedSymbols()
      {
         // Moving a checkout boundary can change even an unedited namespace's representative.
         if (_checkouts != _original.Checkouts) return new SymbolLookup(_sources.Symbols, _checkouts);
         if (_changedPaths == null) return _original._symbols;
         return _original._symbols.AfterEdits(_changedPaths, _original.Sources, _sources, _checkouts);
      }
   }
}
