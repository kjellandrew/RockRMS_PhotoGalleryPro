using System;

using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Flagging. Four attributes on the Photo Gallery Pro File Type (reason, note, flagged by,
    /// flagged at; a blank reason means not flagged) and two endpoints:
    ///   flag   POST, Application View: anyone who can browse flags a photo.
    ///   unflag POST, Application Edit: clears the flag.
    /// Both use Sql and RockEntityModify, with cross-site forgery protection on.
    /// </summary>
    [MigrationNumber( 21, "1.16.0" )]
    public class AddFlagging : Migration
    {
        private const string BinaryFileEntity = "Rock.Model.BinaryFile";
        private const string QualifierColumn = "BinaryFileTypeId";

        public override void Up()
        {
            var proId = GetFileTypeId( SystemGuid.ProFileType );

            AddAttribute( proId, Rock.SystemGuid.FieldType.TEXT, "Flag Reason", AttributeKey.FlagReason,
                "Why the photo was flagged: consent, participation, outdated, quality, duplicate or other. Blank: not flagged. A flagged photo is not used by shortcodes or Insert from Gallery.", 9, string.Empty, SystemGuid.FlagReasonAttribute );
            AddAttribute( proId, Rock.SystemGuid.FieldType.MEMO, "Flag Note", AttributeKey.FlagNote,
                "The flagger's note (required for Other).", 10, string.Empty, SystemGuid.FlagNoteAttribute );
            AddAttribute( proId, Rock.SystemGuid.FieldType.PERSON, "Flagged By", AttributeKey.FlaggedBy,
                "Who flagged the photo.", 11, string.Empty, SystemGuid.FlaggedByAttribute );
            AddAttribute( proId, Rock.SystemGuid.FieldType.DATE_TIME, "Flagged", AttributeKey.FlaggedDateTime,
                "When the photo was flagged.", 12, string.Empty, SystemGuid.FlaggedDateTimeAttribute );

            AddEndpoint( SystemGuid.FlagEndpoint, "flag", "Flags a photo with a reason (anyone who can browse).", 1,
                "{% include '~/Plugins/dev_uplands/PhotoGalleryPro/flag.lava' %}" );
            AddEndpoint( SystemGuid.UnflagEndpoint, "unflag", "Clears a photo's flag.", 2,
                "{% include '~/Plugins/dev_uplands/PhotoGalleryPro/unflag.lava' %}" );
        }

        public override void Down()
        {
            Sql( $"DELETE [LavaEndpoint] WHERE [Guid] IN ('{SystemGuid.FlagEndpoint}', '{SystemGuid.UnflagEndpoint}');" );
            RockMigrationHelper.DeleteAttribute( SystemGuid.FlagReasonAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.FlagNoteAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.FlaggedByAttribute );
            RockMigrationHelper.DeleteAttribute( SystemGuid.FlaggedDateTimeAttribute );
        }

        private void AddEndpoint( string guid, string slug, string description, int securityMode, string template )
        {
            Sql( $@"
DECLARE @AppId int = (SELECT [Id] FROM [LavaApplication] WHERE [Guid] = '{SystemGuid.LavaApplication}');
IF @AppId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM [LavaEndpoint] WHERE [Guid] = '{guid}')
BEGIN
    INSERT INTO [LavaEndpoint] ([Name], [Description], [LavaApplicationId], [Slug], [SecurityMode], [IsSystem], [IsActive], [AdditionalSettingsJson], [HttpMethod], [CodeTemplate], [EnabledLavaCommands], [CreatedDateTime], [ModifiedDateTime], [Guid])
    VALUES (N'{slug}', N'{description.Replace( "'", "''" )}', @AppId, '{slug}', {securityMode}, 0, 1, N'{{""EnableCrossSiteForgeryProtection"":true}}', 1, N'{template.Replace( "'", "''" )}', 'Sql,RockEntityModify', GETDATE(), GETDATE(), '{guid}');
END" );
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
