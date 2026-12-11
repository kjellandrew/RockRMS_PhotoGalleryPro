using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Creates the "Photo Gallery Pro Keywords" Defined Type with a starting set of keywords.
    /// It is separate from the v1 gallery's ImageKeywords Defined Type on purpose.
    /// </summary>
    [MigrationNumber( 1, "1.16.0" )]
    public class CreateKeywordsDefinedType : Migration
    {
        // Lowercase by policy.
        private static readonly string[] SeedKeywords =
        {
            "kids", "students", "groups", "adults", "young adults", "camps", "outreach",
            "global", "local", "lobby", "auditorium", "worship", "middle school", "high school",
            "building", "exterior", "event", "baptism", "care", "prayer", "volunteer",
            "check-in", "cafe", "connecting point", "staff"
        };

        public override void Up()
        {
            RockMigrationHelper.AddDefinedType(
                "Global",
                "Photo Gallery Pro Keywords",
                "Keywords for photos in Photo Gallery Pro. Values are lowercase.",
                SystemGuid.KeywordsDefinedType );

            // Not RockMigrationHelper.UpdateDefinedValueByValue: in Rock 19.8.1 its existence
            // check reads [DefinedValue].[Name], which does not exist ("Invalid column name 'Name'").
            for ( var i = 0; i < SeedKeywords.Length; i++ )
            {
                Sql( string.Format( @"
DECLARE @DefinedTypeId int = (SELECT [Id] FROM [DefinedType] WHERE [Guid] = '{0}')

IF NOT EXISTS ( SELECT [Id] FROM [DefinedValue] WHERE [DefinedTypeId] = @DefinedTypeId AND [Value] = N'{1}' )
BEGIN
    INSERT INTO [DefinedValue] ( [IsSystem], [DefinedTypeId], [Order], [Value], [Description], [IsActive], [Guid] )
    VALUES ( 0, @DefinedTypeId, {2}, N'{1}', N'', 1, NEWID() )
END",
                    SystemGuid.KeywordsDefinedType,
                    SeedKeywords[i].Replace( "'", "''" ),
                    i ) );
            }
        }

        public override void Down()
        {
            Sql( string.Format( @"
DELETE [DefinedValue]
WHERE [DefinedTypeId] = (SELECT [Id] FROM [DefinedType] WHERE [Guid] = '{0}')",
                SystemGuid.KeywordsDefinedType ) );

            RockMigrationHelper.DeleteDefinedType( SystemGuid.KeywordsDefinedType );
        }
    }
}
