using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// At VRL the gallery belongs in the Intranet menu's Tools section (page 164c7a7f…, a VRL page,
    /// not part of Rock). Where that page exists and the gallery page is still where migration 9
    /// put it (under Rock's Tools page), it moves there, last in the list. Everywhere else nothing
    /// changes, and a page someone has moved by hand is left alone.
    /// </summary>
    [MigrationNumber( 13, "1.16.0" )]
    public class MoveGalleryToIntranetTools : Migration
    {
        public override void Up()
        {
            Sql( $@"
DECLARE @NewParentId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{SystemGuid.VrlIntranetToolsPage}');
DECLARE @OldParentId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{Rock.SystemGuid.Page.TOOLS}');

IF @NewParentId IS NOT NULL
BEGIN
    UPDATE [Page]
    SET [ParentPageId] = @NewParentId,
        [Order] = (SELECT ISNULL(MAX([Order]), -1) + 1 FROM [Page] WHERE [ParentPageId] = @NewParentId)
    WHERE [Guid] = '{SystemGuid.GalleryPage}'
      AND [ParentPageId] = @OldParentId;
END" );
        }

        public override void Down()
        {
            Sql( $@"
DECLARE @NewParentId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{SystemGuid.VrlIntranetToolsPage}');
DECLARE @OldParentId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{Rock.SystemGuid.Page.TOOLS}');

IF @NewParentId IS NOT NULL AND @OldParentId IS NOT NULL
    UPDATE [Page] SET [ParentPageId] = @OldParentId
    WHERE [Guid] = '{SystemGuid.GalleryPage}' AND [ParentPageId] = @NewParentId;" );
        }
    }
}
