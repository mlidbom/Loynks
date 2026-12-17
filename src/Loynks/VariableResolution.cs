namespace Loynks;

/// <summary>How to interpret several values supplied for the same path variable.</summary>
public enum VariableResolution
{
   /// <summary>Offer every distinct matching file.</summary>
   AllMatches,
   /// <summary>Use the first supplied value for which the requested file is known to exist.</summary>
   FirstExisting
}
