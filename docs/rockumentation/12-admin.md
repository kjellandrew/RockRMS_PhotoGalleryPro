Setup and cleanup
This chapter is for Rock administrators. Open the setup page: [Photo Gallery Pro setup](https://rock.vrl.church/admin/plugins/photo-gallery-pro). It has three tabs.

### Setup

**Library status** at the top shows how many photos there are, how many are ready for pages, recent uploads and how much space they use. Below it, a checklist shows whether everything the gallery needs is in place, with a link to fix each problem.

![Library status and the checklist]({{img:setup-status}})

Further down the Setup tab:

- **Storage**: the Azure container the photos are kept in.
- **Photographers**: the group whose members can be credited as a photo's photographer. It can be a security role, a serving team or any other group; add outside photographers to Rock and to the group. Without a group, the Photographer field is hidden.
- **Shared event photos**: the address of the web page that holds the shared photos (the page with the photoshare shortcode). The **Copy link** in each event's Share dialog points here, and one page serves every event. Give the full address, starting with https://.

![The Photographers and Shared event photos settings]({{img:setup-photographers-share}})

### Cleanup

![The Cleanup tab]({{img:setup-cleanup}})

- **Photos that need attention**: flagged photos, photos over 3 years old and photos with no date taken. **Show in gallery** opens the gallery showing just those photos.
- **Possible duplicates**: pairs with the same file name, or the same file size and dimensions. Open each to compare and delete one, or mark the pair **Not duplicates** so it isn't listed again.
- **Keywords**: how many photos use each keyword. Delete keywords no photo uses, or **Merge into…** another keyword: its photos get the other keyword and the old one is deleted. Merging can't be undone.

### Permissions

![The Permissions tab]({{img:setup-permissions}})

Tick roles for **Browse**, **Download** and **Upload and edit**. Each column includes the ones before it, so ticking *Upload and edit* also ticks the other two. Rock Administrators can always do everything. Click **Save access** when you're done.

- Turning off Download hides the Download button and the link to the original. It can't stop someone saving a preview they can see.
- Be careful with **All Users** and **All signed-in people**: they open the gallery to everyone.
