# Release notes for Windows and Mac

Each release of {{name}} for Windows and Mac: what changed in it, and what is known not to work yet. The newest is first.

## Version 0.1 (not yet released)

The first release of {{name}} for Windows and Mac.

### What's changed

- **Clean up** scans the folders you choose, groups exact duplicates and similar shots, suggests the best copy of each to keep, and removes the rest into `_Trovolve_Removed` after you review them, with Undo.
- **Categories** finds large videos, screenshots, bursts, blurry shots and what messaging apps saved.
- Videos show a still from them, as the computer itself makes it, and open in its own player at a double-click.
- **Organize** sorts a folder's photos and videos into folders by place and date, with a preview before anything moves, and Undo.
- **Organize** shows its suggested folders on a map of the world, to move and zoom, that is part of {{name}}: it works with no connection, and sends nothing to anyone.
- While something is being fetched, {{name}}'s mark says so.
- **Phones** backs up your iPhone, iPad or Android phone to this computer over Wi-Fi, each file checked as it arrives, and can name the copies by date and make a folder for each trip.
- **Move to Recycle Bin** (Move to Trash on a Mac) sends what waits in `_Trovolve_Removed` to the computer's own bin.
- The free plan removes 10 photos and videos a day. Pro, bought on your phone, covers this computer too.
- Help, Support, the theme (Dark, Light or Follow device setting) and these release notes are in the menu.

### Known issues

- On Windows, photos an iPhone saved as HEIC need Microsoft's HEVC Video Extensions, which many PCs have already and the Microsoft Store otherwise sells for $0.99. Until it is installed, Clean up finds only exact copies of them, and JPEGs an iPhone made from them; afterwards **Read them now** in Clean up reads just those photos.
- A video the computer itself cannot show has no preview picture.
- A first scan of many HEIC photos is slow: about 13 minutes for 7,000 on a laptop. Later scans skip files that have not changed.
- A video's date is shown in this computer's time zone, while a photo's is the time where it was taken.
- On the travel map, a trip's label can lie under a neighbouring pin when two trips are close.
- Heavily recompressed copies are listed as similar shots, not duplicates, on purpose.
- The map shows larger towns and main roads, not streets.
