using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// The setup page: "Photo Gallery Pro" under Admin Tools > Installed Plugins, route
    /// admin/plugins/photo-gallery-pro (skipped if another page already uses it). One HTML Content block that includes setup.lava, which
    /// calls the Setup REST actions. View: Rock Administrators; everyone else denied. Viewing this
    /// page is also what the Setup REST actions check, so granting View here grants setup.
    /// </summary>
    [MigrationNumber( 12, "1.16.0" )]
    public class AddSetupPage : Migration
    {
        private const string Route = "admin/plugins/photo-gallery-pro";
        private const string Template = "{% include '~/Plugins/dev_uplands/PhotoGalleryPro/setup.lava' %}";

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

            RockMigrationHelper.AddPage( true, SystemGuid.InstalledPluginsPage, layoutGuid, "Photo Gallery Pro", "Storage, access and a checklist for the Photo Gallery Pro plugin.", SystemGuid.SetupPage, "ti ti-settings" );
            Sql( $@"UPDATE [Page] SET [IsSystem] = 0, [PageDisplayDescription] = 0, [PageTitle] = N'Photo Gallery Pro', [BrowserTitle] = N'Photo Gallery Pro Setup' WHERE [Guid] = '{SystemGuid.SetupPage}';" );

            Sql( $@"
DECLARE @PageId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{SystemGuid.SetupPage}');
IF @PageId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM [PageRoute] WHERE [Guid] = '{SystemGuid.SetupPageRoute}')
   AND NOT EXISTS (SELECT 1 FROM [PageRoute] WHERE [Route] = N'{Route}')
BEGIN
    INSERT INTO [PageRoute] ([IsSystem], [PageId], [Route], [Guid])
    VALUES (0, @PageId, N'{Route}', '{SystemGuid.SetupPageRoute}');
END" );

            RockMigrationHelper.AddBlock( true, SystemGuid.SetupPage, "", SystemGuid.HtmlContentBlockType, "Photo Gallery Pro Setup", "Main", "", "", 0, SystemGuid.SetupBlock );
            RockMigrationHelper.UpdateHtmlContentBlock( SystemGuid.SetupBlock, Template, SystemGuid.SetupHtmlContent );

            RockMigrationHelper.AddSecurityAuthForPage( SystemGuid.SetupPage, 0, Rock.Security.Authorization.VIEW, true, Rock.SystemGuid.Group.GROUP_ADMINISTRATORS, 0, SystemGuid.SetupViewAdminsAuth );
            RockMigrationHelper.AddSecurityAuthForPage( SystemGuid.SetupPage, 1, Rock.Security.Authorization.VIEW, false, null, ( int ) Rock.Model.SpecialRole.AllUsers, SystemGuid.SetupViewDenyAllAuth );
        }

        public override void Down()
        {
            RockMigrationHelper.DeleteSecurityAuthForPage( SystemGuid.SetupPage );
            RockMigrationHelper.DeleteBlock( SystemGuid.SetupBlock );
            RockMigrationHelper.DeletePageRoute( SystemGuid.SetupPageRoute );
            RockMigrationHelper.DeletePage( SystemGuid.SetupPage );
        }
    }
}
