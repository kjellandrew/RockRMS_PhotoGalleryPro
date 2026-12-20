using System;
using System.Linq;

using Rock.Data;

namespace dev.uplands.PhotoGalleryPro.Field
{
    /// <summary>
    /// One gallery photo as the Photo attribute needs it: names, renditions and whether pages
    /// may show it. "Usable" follows the photo shortcode and Insert from Gallery: processed,
    /// not deleted, not marked Public No, not flagged, taken (else uploaded) within 3 years.
    /// </summary>
    public class PhotoInfo
    {
        public Guid Guid { get; set; }
        public string FileName { get; set; }
        public string Description { get; set; }
        public bool IsTemporary { get; set; }
        public Guid? ThumbGuid { get; set; }
        public string ThumbVersion { get; set; }
        public Guid? MidGuid { get; set; }
        public string MidVersion { get; set; }
        public bool IsPublic { get; set; }
        public bool IsFlagged { get; set; }
        public bool IsOld { get; set; }

        /// <summary>The photo's name for people: its description, else its file name.</summary>
        public string Title => string.IsNullOrWhiteSpace( Description ) ? FileName : Description.Trim();

        /// <summary>True when pages may show the photo.</summary>
        public bool IsUsable => Problem == null;

        /// <summary>Why pages won't show the photo, or null when they will.</summary>
        public string Problem
        {
            get
            {
                if ( IsTemporary ) { return "it was deleted from the gallery"; }
                if ( !ThumbGuid.HasValue ) { return "it is still processing"; }
                if ( IsFlagged ) { return "it is flagged"; }
                if ( !IsPublic ) { return "it is marked Public: No"; }
                if ( IsOld ) { return "it is more than 3 years old"; }
                return null;
            }
        }

        /// <summary>Thumbnail URL (640 px rendition, resized further when width is given).</summary>
        public string ThumbUrl( int width = 0 )
        {
            if ( !ThumbGuid.HasValue ) { return string.Empty; }
            return $"/GetImage.ashx?guid={ThumbGuid.Value:D}" + ( width > 0 ? $"&w={width}" : string.Empty ) + $"&v={ThumbVersion}";
        }

        /// <summary>The largest web copy: the mid-res, or the original when it is 3840 px or smaller.</summary>
        public string ImageUrl()
        {
            return MidGuid.HasValue
                ? $"/GetImage.ashx?guid={MidGuid.Value:D}&v={MidVersion}"
                : $"/GetImage.ashx?guid={Guid:D}";
        }

        /// <summary>Loads a photo of the Photo Gallery Pro File Type, or null when the value isn't one.</summary>
        public static PhotoInfo Get( string value )
        {
            var guid = ParseGuid( value );
            if ( !guid.HasValue ) { return null; }

            using ( var rockContext = new RockContext() )
            {
                return rockContext.Database.SqlQuery<PhotoInfo>( @"
DECLARE @FileTypeId int = (SELECT [Id] FROM [BinaryFileType] WHERE [Guid] = @p0);
DECLARE @ResizedTypeId int = (SELECT [Id] FROM [BinaryFileType] WHERE [Guid] = @p1);
DECLARE @ThumbAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p2);
DECLARE @MidAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p3);
DECLARE @PublicAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p4);
DECLARE @FlagAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p5);
DECLARE @DateTakenAttributeId int = (SELECT [Id] FROM [Attribute] WHERE [Guid] = @p6);
SELECT TOP 1 bf.[Guid], bf.[FileName], ISNULL(bf.[Description], '') AS [Description], bf.[IsTemporary],
       th.[Guid] AS [ThumbGuid], FORMAT(th.[ModifiedDateTime], 'yyyyMMddHHmmss') AS [ThumbVersion],
       md.[Guid] AS [MidGuid], FORMAT(md.[ModifiedDateTime], 'yyyyMMddHHmmss') AS [MidVersion],
       CAST(CASE WHEN LOWER(LTRIM(RTRIM(ISNULL(pub.[Value], '')))) IN ('false', 'no', 'f', 'n', '0') THEN 0 ELSE 1 END AS bit) AS [IsPublic],
       CAST(CASE WHEN LTRIM(RTRIM(ISNULL(fl.[Value], ''))) <> '' THEN 1 ELSE 0 END AS bit) AS [IsFlagged],
       CAST(CASE WHEN COALESCE(TRY_CAST(NULLIF(dtk.[Value], '') AS datetime2), bf.[CreatedDateTime]) < DATEADD(year, -3, GETDATE()) THEN 1 ELSE 0 END AS bit) AS [IsOld]
FROM [BinaryFile] bf
LEFT JOIN [AttributeValue] thv ON thv.[AttributeId] = @ThumbAttributeId AND thv.[EntityId] = bf.[Id]
LEFT JOIN [BinaryFile] th ON th.[Guid] = TRY_CAST(NULLIF(thv.[Value], '') AS uniqueidentifier) AND th.[BinaryFileTypeId] = @ResizedTypeId
LEFT JOIN [AttributeValue] mdv ON mdv.[AttributeId] = @MidAttributeId AND mdv.[EntityId] = bf.[Id]
LEFT JOIN [BinaryFile] md ON md.[Guid] = TRY_CAST(NULLIF(mdv.[Value], '') AS uniqueidentifier) AND md.[BinaryFileTypeId] = @ResizedTypeId
LEFT JOIN [AttributeValue] pub ON pub.[AttributeId] = @PublicAttributeId AND pub.[EntityId] = bf.[Id]
LEFT JOIN [AttributeValue] fl ON fl.[AttributeId] = @FlagAttributeId AND fl.[EntityId] = bf.[Id]
LEFT JOIN [AttributeValue] dtk ON dtk.[AttributeId] = @DateTakenAttributeId AND dtk.[EntityId] = bf.[Id]
WHERE bf.[Guid] = @p7 AND bf.[BinaryFileTypeId] = @FileTypeId;",
                    new Guid( SystemGuid.ProFileType ), new Guid( SystemGuid.ResizedFileType ),
                    new Guid( SystemGuid.ThumbnailAttribute ), new Guid( SystemGuid.MidResAttribute ),
                    new Guid( SystemGuid.IsPublicAttribute ), new Guid( SystemGuid.FlagReasonAttribute ),
                    new Guid( SystemGuid.DateTakenAttribute ), guid.Value ).FirstOrDefault();
            }
        }

        /// <summary>A non-empty Guid from the stored value, or null.</summary>
        public static Guid? ParseGuid( string value )
        {
            Guid guid;
            if ( string.IsNullOrWhiteSpace( value ) || !Guid.TryParse( value.Trim(), out guid ) || guid == Guid.Empty )
            {
                return null;
            }
            return guid;
        }
    }
}
