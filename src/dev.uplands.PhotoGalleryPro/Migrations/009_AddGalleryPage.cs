using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// The plugin's own gallery page: "Photo Gallery Pro" under Intranet > Tools on the internal
    /// site (Rock's Tools page if an install has deleted Intranet > Tools), Full Width layout, route photo-gallery (skipped if another page already uses it).
    /// Holds the Lava Application Content block: an install gets a new block; on dev the block
    /// migration 6 put on page 42049 is moved here (42049 can then be deleted by hand).
    /// Not a system page, so it can be moved, renamed or secured in Rock like any other.
    /// View: Rock Administrators, Web Administrators, Staff Workers, Staff Like Workers; everyone
    /// else denied. The setup page changes these later.
    /// </summary>
    [MigrationNumber( 9, "1.16.0" )]
    public class AddGalleryPage : Migration
    {
        private const string Route = "photo-gallery";
        private const string Template = "{% include '~/Plugins/dev_uplands/PhotoGalleryPro/content.lava' %}";

        public override void Up()
        {
            var layoutGuid = SqlScalar( $@"
SELECT TOP 1 CAST(l.[Guid] AS varchar(36))
FROM [Layout] l
WHERE l.[SiteId] = (SELECT [SiteId] FROM [Layout] WHERE [Id] = (SELECT [LayoutId] FROM [Page] WHERE [Guid] = '{Rock.SystemGuid.Page.INTERNAL_HOMEPAGE}'))
  AND l.[FileName] = 'FullWidth'" ) as string;

            if ( string.IsNullOrEmpty( layoutGuid ) )
            {
                throw new System.Exception( "Photo Gallery Pro: the internal site's FullWidth layout was not found." );
            }

            var parentGuid = SqlScalar( $"SELECT CAST([Guid] AS varchar(36)) FROM [Page] WHERE [Guid] = '{SystemGuid.IntranetToolsPage}'" ) as string
                ?? Rock.SystemGuid.Page.TOOLS;

            RockMigrationHelper.AddPage( true, parentGuid, layoutGuid, "Photo Gallery Pro", "Upload, tag and find photos for the website.", SystemGuid.GalleryPage, "ti ti-library-photo" );
            Sql( $@"UPDATE [Page] SET [IsSystem] = 0, [PageDisplayDescription] = 0, [PageTitle] = N'Photo Gallery Pro', [BrowserTitle] = N'Photo Gallery Pro' WHERE [Guid] = '{SystemGuid.GalleryPage}';" );

            // Route, unless another page already has it
            Sql( $@"
DECLARE @PageId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{SystemGuid.GalleryPage}');
IF @PageId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM [PageRoute] WHERE [Guid] = '{SystemGuid.GalleryPageRoute}')
   AND NOT EXISTS (SELECT 1 FROM [PageRoute] WHERE [Route] = N'{Route}')
BEGIN
    INSERT INTO [PageRoute] ([IsSystem], [PageId], [Route], [Guid])
    VALUES (0, @PageId, N'{Route}', '{SystemGuid.GalleryPageRoute}');
END" );

            // The block: move the existing one (dev), otherwise add it
            Sql( $@"
DECLARE @PageId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{SystemGuid.GalleryPage}');
DECLARE @BlockTypeId int = (SELECT [Id] FROM [BlockType] WHERE [Guid] = '{SystemGuid.LavaApplicationContentBlockType}');

IF @PageId IS NOT NULL AND EXISTS (SELECT 1 FROM [Block] WHERE [Guid] = '{SystemGuid.GalleryBlock}')
BEGIN
    UPDATE [Block] SET [PageId] = @PageId, [LayoutId] = NULL, [SiteId] = NULL, [Zone] = 'Main', [Order] = 0
    WHERE [Guid] = '{SystemGuid.GalleryBlock}';
END
ELSE IF @PageId IS NOT NULL AND @BlockTypeId IS NOT NULL
BEGIN
    INSERT INTO [Block] ([IsSystem], [PageId], [LayoutId], [SiteId], [BlockTypeId], [Zone], [Order], [Name], [PreHtml], [PostHtml], [OutputCacheDuration], [Guid])
    VALUES (0, @PageId, NULL, NULL, @BlockTypeId, 'Main', 0, N'Photo Gallery Pro', N'', N'', 0, '{SystemGuid.GalleryBlock}');

    DECLARE @BlockId int = SCOPE_IDENTITY();
    DECLARE @BlockEntityTypeId int = (SELECT [Id] FROM [EntityType] WHERE [Name] = 'Rock.Model.Block');

    INSERT INTO [AttributeValue] ([IsSystem], [AttributeId], [EntityId], [Value], [Guid])
    SELECT 0, a.[Id], @BlockId, v.[Value], NEWID()
    FROM (VALUES
        ('Application', N'{SystemGuid.LavaApplication}'),
        ('LavaTemplate', N'{Template.Replace( "'", "''" )}')
    ) v([Key], [Value])
    INNER JOIN [Attribute] a ON a.[Key] = v.[Key]
        AND a.[EntityTypeId] = @BlockEntityTypeId
        AND a.[EntityTypeQualifierColumn] = 'BlockTypeId'
        AND a.[EntityTypeQualifierValue] = CAST(@BlockTypeId AS varchar(10));
END" );

            RockMigrationHelper.AddSecurityAuthForPage( SystemGuid.GalleryPage, 0, Rock.Security.Authorization.VIEW, true, Rock.SystemGuid.Group.GROUP_ADMINISTRATORS, 0, SystemGuid.GalleryViewAdminsAuth );
            RockMigrationHelper.AddSecurityAuthForPage( SystemGuid.GalleryPage, 1, Rock.Security.Authorization.VIEW, true, Rock.SystemGuid.Group.GROUP_WEB_ADMINISTRATORS, 0, SystemGuid.GalleryViewWebAdminsAuth );
            RockMigrationHelper.AddSecurityAuthForPage( SystemGuid.GalleryPage, 2, Rock.Security.Authorization.VIEW, true, Rock.SystemGuid.Group.GROUP_STAFF_MEMBERS, 0, SystemGuid.GalleryViewStaffAuth );
            RockMigrationHelper.AddSecurityAuthForPage( SystemGuid.GalleryPage, 3, Rock.Security.Authorization.VIEW, true, Rock.SystemGuid.Group.GROUP_STAFF_LIKE_MEMBERS, 0, SystemGuid.GalleryViewStaffLikeAuth );
            RockMigrationHelper.AddSecurityAuthForPage( SystemGuid.GalleryPage, 4, Rock.Security.Authorization.VIEW, false, null, ( int ) Rock.Model.SpecialRole.AllUsers, SystemGuid.GalleryViewDenyAllAuth );
        }

        public override void Down()
        {
            RockMigrationHelper.DeleteSecurityAuthForPage( SystemGuid.GalleryPage );
            RockMigrationHelper.DeleteBlock( SystemGuid.GalleryBlock );
            RockMigrationHelper.DeletePageRoute( SystemGuid.GalleryPageRoute );
            RockMigrationHelper.DeletePage( SystemGuid.GalleryPage );
        }
    }
}
