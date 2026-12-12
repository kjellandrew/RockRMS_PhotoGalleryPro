using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Adds the batch endpoint to the PhotoGalleryPro Lava Application: POST, Application Edit,
    /// Sql + Modify Entity, cross-site forgery protection on (same as update).
    /// </summary>
    [MigrationNumber( 8, "1.16.0" )]
    public class AddBatchEndpoint : Migration
    {
        private const string Template = "{% include '~/Plugins/dev_uplands/PhotoGalleryPro/batch.lava' %}";

        public override void Up()
        {
            Sql( $@"
DECLARE @AppId int = (SELECT [Id] FROM [LavaApplication] WHERE [Guid] = '{SystemGuid.LavaApplication}');
IF @AppId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM [LavaEndpoint] WHERE [Guid] = '{SystemGuid.BatchEndpoint}')
BEGIN
    INSERT INTO [LavaEndpoint] ([Name], [Description], [LavaApplicationId], [Slug], [SecurityMode], [IsSystem], [IsActive], [AdditionalSettingsJson], [HttpMethod], [CodeTemplate], [EnabledLavaCommands], [CreatedDateTime], [ModifiedDateTime], [Guid])
    VALUES (N'batch', N'Adds or removes keywords, audience and events on several photos, and sets Public.', @AppId, 'batch', 2, 0, 1, N'{{""EnableCrossSiteForgeryProtection"":true}}', 1, N'{Template.Replace( "'", "''" )}', 'Sql,RockEntityModify', GETDATE(), GETDATE(), '{SystemGuid.BatchEndpoint}');
END" );
        }

        public override void Down()
        {
            Sql( $"DELETE [LavaEndpoint] WHERE [Guid] = '{SystemGuid.BatchEndpoint}';" );
        }
    }
}
