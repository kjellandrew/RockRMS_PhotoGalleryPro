Source for the Rockumentation book "Photo Gallery Pro" (production: /rockumentation/photo-gallery-pro).
One file per article, in book order. The first line of each file is the article title; the rest is the article's Markdown.
{{img:name}} stands for a screenshot in ../images/name.(jpg|png); share-guest.png is an animated PNG (APNG). Shortcode text is written in backticks here; on publish each backtick span holding {[ becomes <code> with { and } as &#123; &#125;, so Rock doesn't run it. Upload images with the article editor's upload button. Production's Rockumentation inserts a working
![name](/GetFile.ashx?Guid={guid}); keep that link format. (Dev's older version inserts ~/GetFile.ashx?Id={guid},
which returns 400, and stores the upload as temporary, so Rock Cleanup would delete it after about a day.)
Screenshots come from dev. Links are full https://rock.vrl.church/ addresses: Rockumentation rewrites links that start with / into links to articles in the book.

Cover: ../images/cover.jpg (source cover.svg), set as the book's cover image.

Production images (2026-12-22), BinaryFile Guids:
  share-guest                dcf765e5-0534-4088-b04a-3a311ab89a57
  gallery-grid               1537506b-6c86-41de-b93a-5b79b3499dc6
  filmstrip                  4c3e92bc-ab37-4820-828f-ddbf6b4187a9
  events-view                d8ffb933-f5c1-4e6c-9a12-c250fc19d63d
  details-panel              0ba4a87f-06a5-4b60-8d98-337a339fbf58
  editor-panel               9d8df433-2159-4597-82fc-a69894201954
  download-dialog            59bc8fab-55db-4b4f-8d3b-d5ea574b313e
  flag-dialog                8f602909-8591-4879-8d3e-30577165384d
  bulk-edit                  d14ba580-1c9c-41ee-a966-c86459771271
  share-dialog               e4376920-b071-43df-a03e-07a3cb300098
  upload-step1               11afbec4-d070-4935-bdb8-183598326c69
  upload-step2               919df8aa-dda6-4b50-bd15-27cdfff4db09
  setup-status               4cf73f89-3925-47c0-b0e6-eb07ae730b97
  setup-photographers-share  a61cb678-aeaf-4d24-ae8d-624711b8f0fb
  setup-cleanup              ce5377da-4162-40d4-81af-8e55e0cb76c2
  setup-permissions          92f4345e-2928-42d8-aaae-b17bf16b7db8
  shortcode-bento            1e858b53-9278-4140-a87c-ffaa20a4f2f1   (from new.vrl.church/ministries/adults)
  (share_guest.apng a3841a03-09f0-4d36-9f49-a66ca206d48e is an unused duplicate upload.)

PDF: docs/Photo-Gallery-Pro-Guide.pdf, built by docs/build-pdf.py, uploaded 2026-12-22 as BinaryFile f1678b84-493a-42dd-83a7-9e84c419a2ff (replaces 1405ac00-…) and linked on the Overview.
After changing the docs: rebuild, upload the new PDF in the Overview editor, and update the link (and its version) there and in 01-overview.md.
