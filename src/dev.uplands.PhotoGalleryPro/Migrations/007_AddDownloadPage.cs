using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Staff downloads: the interaction channel that logs them, and the internal page the
    /// download link opens (route photo-download/{PhotoGuid}, hidden from navigation, under the
    /// internal homepage). The page has one HTML Content block that includes download.lava.
    /// View: Rock Administrators, Staff Workers, Staff Like Workers; everyone else denied.
    /// </summary>
    [MigrationNumber( 7, "1.16.0" )]
    public class AddDownloadPage : Migration
    {
        private const string Template = "{% include '~/Plugins/dev_uplands/PhotoGalleryPro/download.lava' %}";

        public override void Up()
        {
            // Interaction channel. No retention limit (downloads are an audit trail);
            // components are photos (BinaryFile), named by file name.
            Sql( $@"
IF NOT EXISTS (SELECT 1 FROM [InteractionChannel] WHERE [Guid] = '{SystemGuid.DownloadInteractionChannel}')
BEGIN
    INSERT INTO [InteractionChannel] ([Name], [ComponentEntityTypeId], [UsesSession], [IsActive], [RetentionDuration],
                                      [CreatedDateTime], [ModifiedDateTime], [Guid])
    VALUES (N'Photo Gallery Pro Downloads',
            (SELECT [Id] FROM [EntityType] WHERE [Name] = 'Rock.Model.BinaryFile'),
            0, 1, NULL, GETDATE(), GETDATE(), '{SystemGuid.DownloadInteractionChannel}');
END" );

            // The internal site's Full Width layout (same site as the internal homepage)
            var layoutGuid = SqlScalar( $@"
SELECT TOP 1 CAST(l.[Guid] AS varchar(36))
FROM [Layout] l
WHERE l.[SiteId] = (SELECT [SiteId] FROM [Layout] WHERE [Id] = (SELECT [LayoutId] FROM [Page] WHERE [Guid] = '{Rock.SystemGuid.Page.INTERNAL_HOMEPAGE}'))
  AND l.[FileName] = 'FullWidth'" ) as string;

            if ( string.IsNullOrEmpty( layoutGuid ) )
            {
                throw new System.Exception( "Photo Gallery Pro: the internal site's FullWidth layout was not found." );
            }

            RockMigrationHelper.AddPage( true, Rock.SystemGuid.Page.INTERNAL_HOMEPAGE, layoutGuid, "Photo Download", "Download a Photo Gallery Pro photo in a chosen size. Opened from a photo's download link.", SystemGuid.DownloadPage, "fa fa-download" );
            Sql( $@"UPDATE [Page] SET [DisplayInNavWhen] = 2, [PageDisplayDescription] = 0, [PageTitle] = N'Download Photo', [BrowserTitle] = N'Download Photo' WHERE [Guid] = '{SystemGuid.DownloadPage}';" );
            RockMigrationHelper.AddOrUpdatePageRoute( SystemGuid.DownloadPage, "photo-download/{PhotoGuid}", SystemGuid.DownloadPageRoute );

            RockMigrationHelper.AddBlock( true, SystemGuid.DownloadPage, "", SystemGuid.HtmlContentBlockType, "Photo Download", "Main", "", "", 0, SystemGuid.DownloadBlock );
            RockMigrationHelper.UpdateHtmlContentBlock( SystemGuid.DownloadBlock, Template, SystemGuid.DownloadHtmlContent );

            // HTML Content block: allow {% sql %} (looked up by key, as the attribute Guid isn't a system constant)
            Sql( $@"
DECLARE @BlockId int = (SELECT [Id] FROM [Block] WHERE [Guid] = '{SystemGuid.DownloadBlock}');
DECLARE @BlockTypeId int = (SELECT [Id] FROM [BlockType] WHERE [Guid] = '{SystemGuid.HtmlContentBlockType}');
DECLARE @AttributeId int = (
    SELECT [Id] FROM [Attribute]
    WHERE [Key] = 'EnabledLavaCommands'
      AND [EntityTypeId] = (SELECT [Id] FROM [EntityType] WHERE [Name] = 'Rock.Model.Block')
      AND [EntityTypeQualifierColumn] = 'BlockTypeId'
      AND [EntityTypeQualifierValue] = CAST(@BlockTypeId AS varchar(10)));

IF @BlockId IS NOT NULL AND @AttributeId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM [AttributeValue] WHERE [AttributeId] = @AttributeId AND [EntityId] = @BlockId)
BEGIN
    INSERT INTO [AttributeValue] ([IsSystem], [AttributeId], [EntityId], [Value], [Guid])
    VALUES (0, @AttributeId, @BlockId, N'Sql', NEWID());
END" );

            RockMigrationHelper.AddSecurityAuthForPage( SystemGuid.DownloadPage, 0, Rock.Security.Authorization.VIEW, true, Rock.SystemGuid.Group.GROUP_ADMINISTRATORS, 0, SystemGuid.DownloadViewAdminsAuth );
            RockMigrationHelper.AddSecurityAuthForPage( SystemGuid.DownloadPage, 1, Rock.Security.Authorization.VIEW, true, Rock.SystemGuid.Group.GROUP_STAFF_MEMBERS, 0, SystemGuid.DownloadViewStaffAuth );
            RockMigrationHelper.AddSecurityAuthForPage( SystemGuid.DownloadPage, 2, Rock.Security.Authorization.VIEW, true, Rock.SystemGuid.Group.GROUP_STAFF_LIKE_MEMBERS, 0, SystemGuid.DownloadViewStaffLikeAuth );
            RockMigrationHelper.AddSecurityAuthForPage( SystemGuid.DownloadPage, 3, Rock.Security.Authorization.VIEW, false, null, ( int ) Rock.Model.SpecialRole.AllUsers, SystemGuid.DownloadViewDenyAllAuth );
        }

        public override void Down()
        {
            RockMigrationHelper.DeleteSecurityAuthForPage( SystemGuid.DownloadPage );
            RockMigrationHelper.DeleteBlock( SystemGuid.DownloadBlock );
            RockMigrationHelper.DeletePage( SystemGuid.DownloadPage );
            // The interaction channel and its logged downloads are kept on purpose.
        }
    }
}
