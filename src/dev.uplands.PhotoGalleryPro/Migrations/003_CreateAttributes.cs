using System;

using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Creates the file attributes on both File Types. Each attribute is qualified to
    /// its own File Type, so none of them is shared with the v1 gallery's File Type.
    /// </summary>
    [MigrationNumber( 3, "1.16.0" )]
    public class CreateAttributes : Migration
    {
        private const string BinaryFileEntity = "Rock.Model.BinaryFile";
        private const string QualifierColumn = "BinaryFileTypeId";

        public override void Up()
        {
            var proId = GetFileTypeId( SystemGuid.ProFileType );
            var resizedId = GetFileTypeId( SystemGuid.ResizedFileType );

            // ----- Photo Gallery Pro (originals) -----

            AddAttribute( proId, Rock.SystemGuid.FieldType.DEFINED_VALUE, "Keywords", AttributeKey.Keywords,
                "Keywords for search. Lowercase.", 0, string.Empty, SystemGuid.KeywordsAttribute );
            RockMigrationHelper.AddDefinedTypeAttributeQualifier( SystemGuid.KeywordsAttribute, SystemGuid.KeywordsDefinedType, SystemGuid.KeywordsDefinedTypeQualifier );
            RockMigrationHelper.UpdateAttributeQualifier( SystemGuid.KeywordsAttribute, "allowmultiple", "True", SystemGuid.KeywordsAllowMultipleQualifier );
            RockMigrationHelper.UpdateAttributeQualifier( SystemGuid.KeywordsAttribute, "AllowAddingNewValues", "True", SystemGuid.KeywordsAllowAddQualifier );

            AddAttribute( proId, Rock.SystemGuid.FieldType.DEFINED_VALUE, "Audience", AttributeKey.Audience,
                "Who the photo is for.", 1, string.Empty, SystemGuid.AudienceAttribute );
            RockMigrationHelper.AddDefinedTypeAttributeQualifier( SystemGuid.AudienceAttribute, Rock.SystemGuid.DefinedType.CONTENT_CHANNEL_AUDIENCE_TYPE, SystemGuid.AudienceDefinedTypeQualifier );
            RockMigrationHelper.UpdateAttributeQualifier( SystemGuid.AudienceAttribute, "allowmultiple", "True", SystemGuid.AudienceAllowMultipleQualifier );

            AddAttribute( proId, Rock.SystemGuid.FieldType.RATING, "Rating", AttributeKey.Rating,
                "0 to 5 stars. Blank means 0.", 2, string.Empty, SystemGuid.RatingAttribute );
            RockMigrationHelper.UpdateAttributeQualifier( SystemGuid.RatingAttribute, "max", "5", SystemGuid.RatingMaxQualifier );

            AddAttribute( proId, Rock.SystemGuid.FieldType.BOOLEAN, "Public", AttributeKey.IsPublic,
                "No keeps the photo out of Insert from Gallery.", 3, "True", SystemGuid.IsPublicAttribute );

            AddAttribute( proId, Rock.SystemGuid.FieldType.DATE_TIME, "Date Taken", AttributeKey.DateTaken,
                "Capture date read from the photo.", 4, string.Empty, SystemGuid.DateTakenAttribute );

            AddAttribute( proId, Rock.SystemGuid.FieldType.IMAGE, "Thumbnail", AttributeKey.Thumbnail,
                "Generated thumbnail. Set by the Photo Gallery Pro job.", 5, string.Empty, SystemGuid.ThumbnailAttribute );
            RockMigrationHelper.UpdateAttributeQualifier( SystemGuid.ThumbnailAttribute, "binaryFileType", SystemGuid.ResizedFileType, SystemGuid.ThumbnailFileTypeQualifier );

            AddAttribute( proId, Rock.SystemGuid.FieldType.IMAGE, "Mid Res", AttributeKey.MidRes,
                "Generated mid-resolution file. Blank when the original is small enough. Set by the Photo Gallery Pro job.", 6, string.Empty, SystemGuid.MidResAttribute );
            RockMigrationHelper.UpdateAttributeQualifier( SystemGuid.MidResAttribute, "binaryFileType", SystemGuid.ResizedFileType, SystemGuid.MidResFileTypeQualifier );

            AddAttribute( proId, Rock.SystemGuid.FieldType.TEXT, "Processing Status", AttributeKey.Status,
                "Blank or Pending, Processing, Ready, Failed. Set by the Photo Gallery Pro job.", 7, string.Empty, SystemGuid.StatusAttribute );

            AddAttribute( proId, Rock.SystemGuid.FieldType.TEXT, "Processing Detail", AttributeKey.StatusDetail,
                "Attempts, start time and the last error. Set by the Photo Gallery Pro job.", 8, string.Empty, SystemGuid.StatusDetailAttribute );

            // ----- Photo Gallery Resized (generated files) -----

            AddAttribute( resizedId, Rock.SystemGuid.FieldType.TEXT, "Source", AttributeKey.Source,
                "GUID of the original this file was made from.", 0, string.Empty, SystemGuid.SourceAttribute );

            AddAttribute( resizedId, Rock.SystemGuid.FieldType.TEXT, "Rendition", AttributeKey.Rendition,
                "thumb or mid.", 1, string.Empty, SystemGuid.RenditionAttribute );
        }

        public override void Down()
        {
            RockMigrationHelper.DeleteAttribute( SystemGuid.KeywordsAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.AudienceAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.RatingAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.IsPublicAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.DateTakenAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.ThumbnailAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.MidResAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.StatusAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.StatusDetailAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.SourceAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.RenditionAttribute );
        }

        private void AddAttribute( int fileTypeId, string fieldTypeGuid, string name, string key, string description, int order, string defaultValue, string guid )
        {
            RockMigrationHelper.AddOrUpdateEntityAttributeByGuid(
                BinaryFileEntity,
                fieldTypeGuid,
                QualifierColumn,
                fileTypeId.ToString(),
                name,
                string.Empty,
                description,
                order,
                defaultValue,
                guid,
                key );
        }

        private int GetFileTypeId( string fileTypeGuid )
        {
            var id = SqlScalar( $"SELECT [Id] FROM [BinaryFileType] WHERE [Guid] = '{fileTypeGuid}'" );
            if ( id == null || id == DBNull.Value )
            {
                throw new InvalidOperationException( $"Photo Gallery Pro: File Type {fileTypeGuid} was not found. Migration 2 must run first." );
            }

            return Convert.ToInt32( id );
        }
    }
}
