using System;
using System.Collections.Generic;
using System.Linq;

using Rock;
using Rock.Data;
using Rock.Model;
using Rock.Web.Cache;

namespace dev.uplands.PhotoGalleryPro.Processing
{
    /// <summary>
    /// Copies what <see cref="MetadataReader"/> found onto a Photo Gallery Pro original.
    /// Fills empty fields only: anything an editor has already set is left alone.
    /// </summary>
    internal static class MetadataApplier
    {
        private const int MaxDescriptionLength = 2000;

        /// <summary>
        /// Returns a short summary for PgpStatusDetail, e.g.
        /// "filled description, rating 4, 3 keywords (1 new); kept existing date taken".
        /// </summary>
        public static string Apply( int binaryFileId, PhotoMetadata metadata )
        {
            var filled = new List<string>();
            var kept = new List<string>();

            using ( var rockContext = new RockContext() )
            {
                // Description is a BinaryFile column. Written with SQL, not an entity save:
                // saving an image BinaryFile makes Rock download and decode the whole original.
                if ( !string.IsNullOrWhiteSpace( metadata.Description ) )
                {
                    var description = metadata.Description.Trim();
                    if ( description.Length > MaxDescriptionLength )
                    {
                        description = description.Substring( 0, MaxDescriptionLength );
                    }

                    var rows = rockContext.Database.ExecuteSqlCommand( @"
UPDATE [BinaryFile]
SET [Description] = @p0
WHERE [Id] = @p1
  AND ( [Description] IS NULL OR LTRIM( RTRIM( [Description] ) ) = '' )",
                        description, binaryFileId );

                    if ( rows > 0 )
                    {
                        filled.Add( "description" );
                    }
                    else
                    {
                        kept.Add( "description" );
                    }
                }

                var file = new BinaryFileService( rockContext ).Get( binaryFileId );
                if ( file == null )
                {
                    return "skipped: file not found";
                }

                file.LoadAttributes( rockContext );

                // Blank and 0 both mean unrated (gallery policy, and Lightroom's). Rock's Rating
                // control saves "0" whenever the file's edit form is saved, so 0 must count as empty.
                if ( metadata.Rating > 0 )
                {
                    if ( ( file.GetAttributeValue( AttributeKey.Rating ).AsIntegerOrNull() ?? 0 ) <= 0 )
                    {
                        Save( file.Id, SystemGuid.RatingAttribute, metadata.Rating.ToString(), rockContext );
                        filled.Add( "rating " + metadata.Rating );
                    }
                    else
                    {
                        kept.Add( "rating" );
                    }
                }

                if ( metadata.DateTaken.HasValue )
                {
                    if ( string.IsNullOrWhiteSpace( file.GetAttributeValue( AttributeKey.DateTaken ) ) )
                    {
                        Save( file.Id, SystemGuid.DateTakenAttribute, metadata.DateTaken.Value.ToString( "o" ), rockContext );
                        filled.Add( "date taken" );
                    }
                    else
                    {
                        kept.Add( "date taken" );
                    }
                }

                if ( metadata.Keywords.Count > 0 )
                {
                    if ( string.IsNullOrWhiteSpace( file.GetAttributeValue( AttributeKey.Keywords ) ) )
                    {
                        int created;
                        var guids = GetOrCreateKeywords( metadata.Keywords, rockContext, out created );
                        if ( guids.Count > 0 )
                        {
                            Save( file.Id, SystemGuid.KeywordsAttribute, string.Join( ",", guids ), rockContext );
                            filled.Add( guids.Count + ( guids.Count == 1 ? " keyword" : " keywords" ) + ( created > 0 ? " (" + created + " new)" : string.Empty ) );
                        }
                    }
                    else
                    {
                        kept.Add( "keywords" );
                    }
                }
            }

            var parts = new List<string>();
            if ( filled.Count > 0 )
            {
                parts.Add( "filled " + string.Join( ", ", filled ) );
            }

            if ( kept.Count > 0 )
            {
                parts.Add( "kept existing " + string.Join( ", ", kept ) );
            }

            return parts.Count > 0 ? string.Join( "; ", parts ) : "none found";
        }

        /// <summary>
        /// Matches each keyword to a "Photo Gallery Pro Keywords" value (case-insensitive) and
        /// creates the missing ones. Returns lowercase Defined Value GUIDs in the keywords' order.
        /// </summary>
        private static List<string> GetOrCreateKeywords( List<string> keywords, RockContext rockContext, out int created )
        {
            created = 0;

            var definedType = DefinedTypeCache.Get( new Guid( SystemGuid.KeywordsDefinedType ) );
            if ( definedType == null )
            {
                return new List<string>();
            }

            var service = new DefinedValueService( rockContext );
            var existing = service.Queryable()
                .Where( v => v.DefinedTypeId == definedType.Id )
                .ToList();

            var byValue = new Dictionary<string, DefinedValue>( StringComparer.OrdinalIgnoreCase );
            foreach ( var value in existing )
            {
                var key = MetadataReader.NormalizeKeyword( value.Value );
                if ( key.Length > 0 && !byValue.ContainsKey( key ) )
                {
                    byValue.Add( key, value );
                }
            }

            var nextOrder = existing.Count == 0 ? 0 : existing.Max( v => v.Order ) + 1;
            var result = new List<DefinedValue>();

            foreach ( var keyword in keywords )
            {
                DefinedValue value;
                if ( !byValue.TryGetValue( keyword, out value ) )
                {
                    value = new DefinedValue
                    {
                        DefinedTypeId = definedType.Id,
                        Value = keyword,
                        Description = string.Empty,
                        Order = nextOrder++,
                        IsActive = true
                    };
                    service.Add( value );
                    byValue.Add( keyword, value );
                    created++;
                }

                if ( !result.Contains( value ) )
                {
                    result.Add( value );
                }
            }

            if ( created > 0 )
            {
                rockContext.SaveChanges();
            }

            return result.Select( v => v.Guid.ToString().ToLowerInvariant() ).ToList();
        }

        private static void Save( int entityId, string attributeGuid, string value, RockContext rockContext )
        {
            Rock.Attribute.Helper.SaveAttributeValue( entityId, AttributeCache.Get( new Guid( attributeGuid ) ), value, rockContext );
        }
    }
}
