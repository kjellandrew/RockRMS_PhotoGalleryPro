using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// The gallery belongs under Intranet > Tools (a core Rock page). An earlier version of
    /// migration 9 put it under Rock's Tools page; where it is still there, it moves, last in the
    /// list. New installs already create it in the right place (nothing to do), and a page someone
    /// has moved by hand is left alone.
    /// </summary>
    [MigrationNumber( 13, "1.16.0" )]
    public class MoveGalleryToIntranetTools : Migration
    {
        public override void Up()
        {
            Sql( $@"
DECLARE @NewParentId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{SystemGuid.IntranetToolsPage}');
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
DECLARE @NewParentId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{SystemGuid.IntranetToolsPage}');
DECLARE @OldParentId int = (SELECT [Id] FROM [Page] WHERE [Guid] = '{Rock.SystemGuid.Page.TOOLS}');

IF @NewParentId IS NOT NULL AND @OldParentId IS NOT NULL
    UPDATE [Page] SET [ParentPageId] = @OldParentId
    WHERE [Guid] = '{SystemGuid.GalleryPage}' AND [ParentPageId] = @NewParentId;" );
        }
    }
}
