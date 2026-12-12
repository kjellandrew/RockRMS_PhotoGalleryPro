using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Security on Rock's default roles only (fixed GUIDs, present on every install), in place of
    /// the rules migrations 2 and 5 added for roles found by name ("RSR - Website Editors",
    /// "RSR - Rock Administration"), which exist only at VRL.
    ///   Browse and download: Rock Administrators, Web Administrators, Staff Workers, Staff Like Workers
    ///     (Lava app Execute View; the gallery and download pages' View).
    ///   Upload and edit: Rock Administrators, Web Administrators
    ///     (Lava app Execute Edit; Edit on the Photo Gallery Pro File Type, which the uploader and the
    ///     Process action check; Edit on the keyword Defined Type, for new keywords).
    /// The setup page changes these later. Rules for other roles added by hand in Rock are left alone.
    /// </summary>
    [MigrationNumber( 10, "1.16.0" )]
    public class UseDefaultRoles : Migration
    {
        public override void Up()
        {
            // The name-based rules
            Sql( $@"
DELETE [Auth] WHERE [Guid] IN (
    '{SystemGuid.ProEditEditorsAuth}',
    '{SystemGuid.AppExecuteViewEditorsAuth}', '{SystemGuid.AppExecuteViewRockAdminAuth}',
    '{SystemGuid.AppExecuteEditEditorsAuth}', '{SystemGuid.AppExecuteEditRockAdminAuth}');" );

            const string app = "Rock.Model.LavaApplication";
            const string fileType = "Rock.Model.BinaryFileType";
            const string definedType = "Rock.Model.DefinedType";
            const string page = "Rock.Model.Page";

            AddAllow( app, "LavaApplication", SystemGuid.LavaApplication, "ExecuteView", 1, Rock.SystemGuid.Group.GROUP_WEB_ADMINISTRATORS, SystemGuid.AppExecuteViewWebAdminsAuth );
            AddAllow( app, "LavaApplication", SystemGuid.LavaApplication, "ExecuteView", 2, Rock.SystemGuid.Group.GROUP_STAFF_MEMBERS, SystemGuid.AppExecuteViewStaffAuth );
            AddAllow( app, "LavaApplication", SystemGuid.LavaApplication, "ExecuteView", 3, Rock.SystemGuid.Group.GROUP_STAFF_LIKE_MEMBERS, SystemGuid.AppExecuteViewStaffLikeAuth );
            AddAllow( app, "LavaApplication", SystemGuid.LavaApplication, "ExecuteEdit", 1, Rock.SystemGuid.Group.GROUP_WEB_ADMINISTRATORS, SystemGuid.AppExecuteEditWebAdminsAuth );

            AddAllow( fileType, "BinaryFileType", SystemGuid.ProFileType, "Edit", 1, Rock.SystemGuid.Group.GROUP_WEB_ADMINISTRATORS, SystemGuid.ProEditWebAdminsAuth );

            AddAllow( definedType, "DefinedType", SystemGuid.KeywordsDefinedType, "Edit", 0, Rock.SystemGuid.Group.GROUP_ADMINISTRATORS, SystemGuid.KeywordsEditAdminsAuth );
            AddAllow( definedType, "DefinedType", SystemGuid.KeywordsDefinedType, "Edit", 1, Rock.SystemGuid.Group.GROUP_WEB_ADMINISTRATORS, SystemGuid.KeywordsEditWebAdminsAuth );

            AddAllow( page, "Page", SystemGuid.DownloadPage, "View", 1, Rock.SystemGuid.Group.GROUP_WEB_ADMINISTRATORS, SystemGuid.DownloadViewWebAdminsAuth );

            // Keep the order tidy: allows first (by role), the deny-all rule last
            Sql( $@"
UPDATE [Auth] SET [Order] = 0 WHERE [Guid] = '{SystemGuid.ProEditAdminsAuth}';
UPDATE [Auth] SET [Order] = 2 WHERE [Guid] = '{SystemGuid.ProEditDenyAllAuth}';
UPDATE [Auth] SET [Order] = 0 WHERE [Guid] IN ('{SystemGuid.AppExecuteViewAdminsAuth}', '{SystemGuid.AppExecuteEditAdminsAuth}');
UPDATE [Auth] SET [Order] = 0 WHERE [Guid] = '{SystemGuid.DownloadViewAdminsAuth}';
UPDATE [Auth] SET [Order] = 2 WHERE [Guid] = '{SystemGuid.DownloadViewStaffAuth}';
UPDATE [Auth] SET [Order] = 3 WHERE [Guid] = '{SystemGuid.DownloadViewStaffLikeAuth}';
UPDATE [Auth] SET [Order] = 4 WHERE [Guid] = '{SystemGuid.DownloadViewDenyAllAuth}';" );
        }

        public override void Down()
        {
            Sql( $@"
DELETE [Auth] WHERE [Guid] IN (
    '{SystemGuid.AppExecuteViewWebAdminsAuth}', '{SystemGuid.AppExecuteViewStaffAuth}', '{SystemGuid.AppExecuteViewStaffLikeAuth}',
    '{SystemGuid.AppExecuteEditWebAdminsAuth}', '{SystemGuid.ProEditWebAdminsAuth}',
    '{SystemGuid.KeywordsEditAdminsAuth}', '{SystemGuid.KeywordsEditWebAdminsAuth}', '{SystemGuid.DownloadViewWebAdminsAuth}');" );
        }

        /// <summary>
        /// Adds one Allow rule for a group (by Guid) on an entity (by Guid). Skipped when the entity
        /// or group is missing, the rule exists, or the group already has that action there.
        /// </summary>
        private void AddAllow( string entityTypeName, string table, string entityGuid, string action, int order, string groupGuid, string authGuid )
        {
            Sql( $@"
DECLARE @EntityTypeId int = (SELECT [Id] FROM [EntityType] WHERE [Name] = '{entityTypeName}');
DECLARE @EntityId int = (SELECT [Id] FROM [{table}] WHERE [Guid] = '{entityGuid}');
DECLARE @GroupId int = (SELECT [Id] FROM [Group] WHERE [Guid] = '{groupGuid}');
IF @EntityTypeId IS NOT NULL AND @EntityId IS NOT NULL AND @GroupId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM [Auth] WHERE [Guid] = '{authGuid}')
   AND NOT EXISTS (SELECT 1 FROM [Auth] WHERE [EntityTypeId] = @EntityTypeId AND [EntityId] = @EntityId AND [Action] = '{action}' AND [GroupId] = @GroupId AND [AllowOrDeny] = 'A')
BEGIN
    INSERT INTO [Auth] ([EntityTypeId], [EntityId], [Order], [Action], [AllowOrDeny], [SpecialRole], [GroupId], [Guid])
    VALUES (@EntityTypeId, @EntityId, {order}, '{action}', 'A', 0, @GroupId, '{authGuid}');
END" );
        }
    }
}
