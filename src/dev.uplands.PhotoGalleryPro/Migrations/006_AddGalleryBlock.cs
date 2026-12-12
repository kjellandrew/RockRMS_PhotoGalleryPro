using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Puts a Lava Application Content block for the PhotoGalleryPro app on the gallery page
    /// (dev page 42049, made by hand for it). The block's template is one include of
    /// content.lava. Adds nothing when the page doesn't exist (production, other installs):
    /// there the block is added by hand, or a later migration targets that page.
    /// </summary>
    [MigrationNumber( 6, "1.16.0" )]
    public class AddGalleryBlock : Migration
    {
        private const string Template = "{% include '~/Plugins/dev_uplands/PhotoGalleryPro/content.lava' %}";

        public override void Up()
        {
            Sql( $@"
DECLARE @PageId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{SystemGuid.LegacyDevGalleryPage}');
DECLARE @BlockTypeId int = (SELECT [Id] FROM [BlockType] WHERE [Guid] = '{SystemGuid.LavaApplicationContentBlockType}');

IF @PageId IS NOT NULL AND @BlockTypeId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM [Block] WHERE [Guid] = '{SystemGuid.GalleryBlock}')
BEGIN
    DECLARE @Order int = ISNULL((SELECT MAX([Order]) + 1 FROM [Block] WHERE [PageId] = @PageId AND [Zone] = 'Main'), 0);

    INSERT INTO [Block] ([IsSystem], [PageId], [LayoutId], [SiteId], [BlockTypeId], [Zone], [Order], [Name], [PreHtml], [PostHtml], [OutputCacheDuration], [Guid])
    VALUES (0, @PageId, NULL, NULL, @BlockTypeId, 'Main', @Order, N'Photo Gallery Pro', N'', N'', 0, '{SystemGuid.GalleryBlock}');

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
        }

        public override void Down()
        {
            Sql( $@"
DECLARE @BlockId int = (SELECT [Id] FROM [Block] WHERE [Guid] = '{SystemGuid.GalleryBlock}');
IF @BlockId IS NOT NULL
BEGIN
    DELETE [AttributeValue]
    WHERE [EntityId] = @BlockId
      AND [AttributeId] IN (SELECT [Id] FROM [Attribute] WHERE [EntityTypeId] = (SELECT [Id] FROM [EntityType] WHERE [Name] = 'Rock.Model.Block'));
    DELETE [Block] WHERE [Id] = @BlockId;
END" );
        }
    }
}
