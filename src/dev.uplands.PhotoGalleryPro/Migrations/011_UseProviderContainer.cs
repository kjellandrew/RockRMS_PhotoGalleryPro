using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Both File Types use the Azure provider's Default Container Name: clears the container
    /// migration 2 used to set ("vrlpublic"). A container someone chose by hand is left alone, and
    /// so are the folders. Files already uploaded keep the container and folder Rock stored on
    /// each of them, so they are read and deleted where they are.
    /// </summary>
    [MigrationNumber( 11, "1.16.0" )]
    public class UseProviderContainer : Migration
    {
        /// <summary>Rock core File Type attribute "Azure Blob Container Name".</summary>
        private const string ContainerNameAttribute = "5D921DDE-623A-4079-B987-25C74B4CDB7B";

        public override void Up()
        {
            Sql( $@"
DELETE av
FROM [AttributeValue] av
INNER JOIN [Attribute] a ON a.[Id] = av.[AttributeId]
INNER JOIN [BinaryFileType] t ON t.[Id] = av.[EntityId]
WHERE a.[Guid] = '{ContainerNameAttribute}'
  AND t.[Guid] IN ('{SystemGuid.ProFileType}', '{SystemGuid.ResizedFileType}')
  AND av.[Value] = N'vrlpublic';" );
        }

        public override void Down()
        {
            // Nothing to restore: the provider's default container is used.
        }
    }
}
