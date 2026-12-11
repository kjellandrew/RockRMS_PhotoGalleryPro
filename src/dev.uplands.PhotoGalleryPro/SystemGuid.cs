namespace dev.uplands.PhotoGalleryPro
{
    /// <summary>
    /// Fixed GUIDs for everything this plugin creates or registers.
    /// Never change a GUID once it has shipped.
    /// </summary>
    public static class SystemGuid
    {
        #region File Types

        /// <summary>File Type "Photo Gallery Pro": the full-resolution originals.</summary>
        public const string ProFileType = "83deab58-3e98-430b-ad2a-90b8fbe0c3ff";

        /// <summary>File Type "Photo Gallery Resized": the generated thumbnail and mid-res files.</summary>
        public const string ResizedFileType = "1fb2d8d9-8015-4adc-931b-54c770b70c35";

        #endregion

        #region Defined Types

        /// <summary>Defined Type "Photo Gallery Pro Keywords".</summary>
        public const string KeywordsDefinedType = "2007379f-0ea3-4607-b0b1-2e1ef7153668";

        #endregion

        #region Attributes on Photo Gallery Pro files

        public const string KeywordsAttribute = "7c782469-e9e8-4fb9-898c-53aefdb141bb";
        public const string AudienceAttribute = "f03feefa-1f4e-4d2a-9b6d-3f0e25aa5cde";
        public const string RatingAttribute = "61e567bd-760f-4464-b84d-83d4e3c885c0";
        public const string IsPublicAttribute = "2b975e68-9aa5-46be-a2fe-c43a3cc18c22";
        public const string DateTakenAttribute = "c908006a-f8a5-4a60-b33a-48ee53050ef6";
        public const string ThumbnailAttribute = "03523789-e61d-4a53-92e6-f9d08e8f4c8e";
        public const string MidResAttribute = "e05e356d-f369-4659-8c30-31b6d93a236f";
        public const string StatusAttribute = "ec88cad7-7989-470b-8d79-3e2dce11c728";
        public const string StatusDetailAttribute = "9baf57b5-6680-4c06-b7fd-14f54e98afb7";

        #endregion

        #region Attributes on Photo Gallery Resized files

        public const string SourceAttribute = "abd7c08f-a5ab-4a2b-8ea3-df7000362ce7";
        public const string RenditionAttribute = "0d447cc3-4de5-4175-8cef-728fd2811455";

        #endregion

        #region Attribute qualifiers

        public const string KeywordsDefinedTypeQualifier = "19dc7ee7-923c-4da8-92a3-1326adab8df5";
        public const string KeywordsAllowMultipleQualifier = "cfd5d1f6-921e-4782-88dd-59e13841c6dc";
        public const string KeywordsAllowAddQualifier = "e1df069f-d10a-4bdc-b7c6-e2209d8825c2";
        public const string AudienceDefinedTypeQualifier = "ff08737f-7bdd-4904-8b05-46b454771d4d";
        public const string AudienceAllowMultipleQualifier = "49da5fb3-4d14-4433-9953-60b28edcdd5e";
        public const string RatingMaxQualifier = "fed3b374-85bd-41df-ae85-52f5d2364c41";
        public const string ThumbnailFileTypeQualifier = "5959a483-5234-4852-9bb6-39e30177bf8a";
        public const string MidResFileTypeQualifier = "890852f2-c197-4bbe-a201-f2f57abb6cca";

        #endregion

        #region Security (Auth rows)

        public const string ProEditEditorsAuth = "706e8559-d3b1-457f-961b-4239dd57c190";
        public const string ProEditAdminsAuth = "f8fa3649-60c2-4338-8f8e-bfc104e871cb";
        public const string ProEditDenyAllAuth = "b795257c-2f16-4afa-b5fc-eb09f23da560";
        public const string ResizedEditAdminsAuth = "59fe94f2-fdfd-40e7-b55c-0be55334527d";
        public const string ResizedEditDenyAllAuth = "8f24181f-efc5-4e4c-8af9-4e1e63bac1c1";

        #endregion

        #region REST

        /// <summary>REST controller registration.</summary>
        public const string RestController = "c1b7ef96-be87-4eb3-a4ff-cb4b2ed34522";

        /// <summary>REST action: GET Status.</summary>
        public const string StatusRestAction = "468b79e0-2b3e-4eb5-9395-0bd69ae72c54";

        /// <summary>REST action: POST Process.</summary>
        public const string ProcessRestAction = "43516ac9-35c1-44cb-b751-deb379d5e827";

        #endregion

        #region Jobs

        /// <summary>Service Job "Photo Gallery Pro: Process Photos".</summary>
        public const string ProcessPhotosJob = "60c39abc-c0c0-45b1-a7cb-f835a7147c44";

        #endregion
    }

    /// <summary>
    /// Attribute keys. The Pgp prefix keeps them visibly apart from the v1 gallery's keys.
    /// </summary>
    public static class AttributeKey
    {
        public const string Keywords = "PgpKeywords";
        public const string Audience = "PgpAudience";
        public const string Rating = "PgpRating";
        public const string IsPublic = "PgpIsPublic";
        public const string DateTaken = "PgpDateTaken";
        public const string Thumbnail = "PgpThumbnail";
        public const string MidRes = "PgpMidRes";
        public const string Status = "PgpStatus";
        public const string StatusDetail = "PgpStatusDetail";

        /// <summary>On a resized file: the GUID of the original it was made from.</summary>
        public const string Source = "PgpSource";

        /// <summary>On a resized file: "thumb" or "mid".</summary>
        public const string Rendition = "PgpRendition";
    }
}
