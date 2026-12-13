using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Adds the duplicates endpoint to the PhotoGalleryPro Lava Application: POST, Application Edit
    /// (only people who can upload ask it), Sql, cross-site forgery protection on. Before an upload
    /// the gallery sends the file names and gets back the photos that already have them.
    /// </summary>
    [MigrationNumber( 19, "1.16.0" )]
    public class AddDuplicatesEndpoint : Migration
    {
        private const string Template = "{% include '~/Plugins/dev_uplands/PhotoGalleryPro/duplicates.lava' %}";

        public override void Up()
        {
            Sql( $@"
DECLARE @AppId int = (SELECT [Id] FROM [LavaApplication] WHERE [Guid] = '{SystemGuid.LavaApplication}');
IF @AppId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM [LavaEndpoint] WHERE [Guid] = '{SystemGuid.DuplicatesEndpoint}')
BEGIN
    INSERT INTO [LavaEndpoint] ([Name], [Description], [LavaApplicationId], [Slug], [SecurityMode], [IsSystem], [IsActive], [AdditionalSettingsJson], [HttpMethod], [CodeTemplate], [EnabledLavaCommands], [CreatedDateTime], [ModifiedDateTime], [Guid])
    VALUES (N'duplicates', N'Finds photos that already have the file names about to be uploaded.', @AppId, 'duplicates', 2, 0, 1, N'{{""EnableCrossSiteForgeryProtection"":true}}', 1, N'{Template.Replace( "'", "''" )}', 'Sql', GETDATE(), GETDATE(), '{SystemGuid.DuplicatesEndpoint}');
END" );
        }

        public override void Down()
        {
            Sql( $"DELETE [LavaEndpoint] WHERE [Guid] = '{SystemGuid.DuplicatesEndpoint}';" );
        }
    }
}
