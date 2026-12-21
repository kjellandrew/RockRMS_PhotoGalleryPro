Source for the Rockumentation book "Photo Gallery Pro" (production: /rockumentation/photo-gallery-pro).
One file per article, in book order. The first line of each file is the article title; the rest is the article's Markdown.
{{img:name}} stands for a screenshot in ../images/name.png. Upload images with the article editor's upload button. Production's Rockumentation inserts a working
![name](/GetFile.ashx?Guid={guid}); keep that link format. (Dev's older version inserts ~/GetFile.ashx?Id={guid},
which returns 400, and stores the upload as temporary, so Rock Cleanup would delete it after about a day.)
Screenshots come from dev. Links are full https://rock.vrl.church/ addresses: Rockumentation rewrites links that start with / into links to articles in the book.

Production images (2026-12-19), BinaryFile Guids:
  gallery-grid       02514e94-d247-44a8-8673-937bb560729b   Overview
  filmstrip          76366eb5-c039-4288-b3b2-0714db8ec6bb   Finding photos
  details-panel      27f95d28-de75-48a1-913b-14198dab12b2   Photo details
  download-dialog    fc604ffa-b438-4ae6-b1b2-6d124206401a   Downloading a photo
  flag-dialog        48f215f7-086d-4878-b993-4d17b61e5d9b   Flagging a photo
  editor-panel       ddff278b-2787-4d2b-a447-3333231b713b   Editing photos
  bulk-edit          884fdd84-d8b3-4c59-bf74-74d8da3f79f3   Editing photos
  setup-cleanup      ce165c0a-0c72-4b2e-8183-69727c95fd47   Setup and cleanup
  setup-permissions  cfbe70d3-5c31-4fc2-aeed-4d959a4819b8   Setup and cleanup
