using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Adds the favorite endpoint to the PhotoGalleryPro Lava Application: POST, Application View
    /// (a favorite only affects the person who sets it, so browsing is enough), Sql, cross-site
    /// forgery protection on. Favorites are Following rows with purpose key PHOTO-GALLERY-PRO-FAVORITE.
    /// </summary>
    [MigrationNumber( 20, "1.16.0" )]
    public class AddFavoriteEndpoint : Migration
    {
        private const string Template = "{% include '~/Plugins/dev_uplands/PhotoGalleryPro/favorite.lava' %}";

        public override void Up()
        {
            Sql( $@"
DECLARE @AppId int = (SELECT [Id] FROM [LavaApplication] WHERE [Guid] = '{SystemGuid.LavaApplication}');
IF @AppId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM [LavaEndpoint] WHERE [Guid] = '{SystemGuid.FavoriteEndpoint}')
BEGIN
    INSERT INTO [LavaEndpoint] ([Name], [Description], [LavaApplicationId], [Slug], [SecurityMode], [IsSystem], [IsActive], [AdditionalSettingsJson], [HttpMethod], [CodeTemplate], [EnabledLavaCommands], [CreatedDateTime], [ModifiedDateTime], [Guid])
    VALUES (N'favorite', N'Adds or removes the current person''s favorite on a photo.', @AppId, 'favorite', 1, 0, 1, N'{{""EnableCrossSiteForgeryProtection"":true}}', 1, N'{Template.Replace( "'", "''" )}', 'Sql', GETDATE(), GETDATE(), '{SystemGuid.FavoriteEndpoint}');
END" );
        }

        public override void Down()
        {
            Sql( $@"
DELETE [LavaEndpoint] WHERE [Guid] = '{SystemGuid.FavoriteEndpoint}';
DELETE [Following] WHERE [PurposeKey] = '{FollowingPurposeKey.Favorite}';" );
        }
    }
}
