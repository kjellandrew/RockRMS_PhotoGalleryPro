using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Adds the "Photo Gallery Pro: Process Photos" job, every 2 minutes. The gallery also
    /// starts processing right after an upload; the schedule catches photos added any other way
    /// and retries failures.
    /// </summary>
    [MigrationNumber( 4, "1.16.0" )]
    public class CreateProcessPhotosJob : Migration
    {
        public override void Up()
        {
            Sql( string.Format( @"
IF NOT EXISTS ( SELECT [Id] FROM [ServiceJob] WHERE [Guid] = '{0}' )
BEGIN
    INSERT INTO [ServiceJob] ( [IsSystem], [IsActive], [Name], [Description], [Class], [CronExpression], [NotificationStatus], [Guid] )
    VALUES (
        0,
        1,
        N'Photo Gallery Pro: Process Photos',
        N'Makes the thumbnail and mid-res files for new Photo Gallery Pro photos, one photo at a time.',
        N'dev.uplands.PhotoGalleryPro.Jobs.ProcessPhotos',
        N'0 0/2 * 1/1 * ? *',
        1,
        '{0}' )
END",
                SystemGuid.ProcessPhotosJob ) );
        }

        public override void Down()
        {
            Sql( string.Format( @"
DECLARE @JobId int = ( SELECT [Id] FROM [ServiceJob] WHERE [Guid] = '{0}' )
IF @JobId IS NOT NULL
BEGIN
    DELETE [ServiceJobHistory] WHERE [ServiceJobId] = @JobId
    DELETE [ServiceJob] WHERE [Id] = @JobId
END",
                SystemGuid.ProcessPhotosJob ) );
        }
    }
}
