using System.ComponentModel;
using System.Threading;

using Rock;
using Rock.Attribute;
using Rock.Jobs;

using dev.uplands.PhotoGalleryPro.Processing;

namespace dev.uplands.PhotoGalleryPro.Jobs
{
    /// <summary>
    /// Makes the thumbnail and mid-res files for new Photo Gallery Pro photos.
    /// Runs on its schedule and is also started by the gallery right after an upload
    /// (POST api/dev_uplands/PhotoGalleryPro/Process); the two never run at the same time.
    /// At most once an hour it also removes what purged photos left behind (OrphanSweeper).
    /// </summary>
    [DisplayName( "Photo Gallery Pro: Process Photos" )]
    [Description( "Makes the thumbnail and mid-res files for new Photo Gallery Pro photos, one photo at a time, and hourly removes the files and event links of photos Rock Cleanup has purged." )]

    [IntegerField( "Max Megapixels",
        Description = "Photos larger than this are marked Failed without being opened. Decoding takes about 3 MB of memory per megapixel.",
        IsRequired = true,
        DefaultIntegerValue = PhotoProcessor.DefaultMaxMegapixels,
        Key = "MaxMegapixels",
        Order = 0 )]
    public class ProcessPhotos : RockJob
    {
        public override void Execute()
        {
            var maxMegapixels = GetAttributeValue( "MaxMegapixels" ).AsIntegerOrNull() ?? PhotoProcessor.DefaultMaxMegapixels;

            var result = PhotoProcessor.RunPending( maxMegapixels, CancellationToken.None );

            var sweep = OrphanSweeper.RunIfDue();

            Result = result.ToString() + ( sweep != null ? " " + sweep.ToString() : string.Empty );
        }
    }
}
