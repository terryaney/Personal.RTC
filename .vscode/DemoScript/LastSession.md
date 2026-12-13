OK, I'm working with Sonnet session of 'Presentation script and polish' but I need to make a handful of changes across the site for features and based on demo.

Features:

1. I've moved all photos to import from into .vscode\PhotoImports\* adjust importer and prototypes as needed.
2. Any files we were pulling from old site, lets make a copy of the file one time into the PhotoImports\ location on this site.  You can put it into a relavant folder that exists or create one and put it there.  You can confirm with me if you want.  Just want it all self contained within my code base.  Then update the importer so the source of files is correct.
   1. IMPORTANT - Gallery.ProShopImage*.jpg, I want to rename those so they are easily updated when club wants to update them they are easy to identify.
      1. 3.jpg = ProShop.Racquets.jpg
      2. 2..jpg = ProShop.Apparel.jpg
      3. 1.jpg = ProShop.Strings.jpg
   2. Contained - as I said importer has to be self contained.  I've been working on this on my desktop, but I want to clone repo onto my laptop and tell AI to import the db - so EVERYTHING I need needs to be within .vscode\* somewhere.
3. Change the importer to put Kourni 2nd before Josh, and just change label to Korni Staniszewska (no quoted nickname)
4. Programs with 'special days' (i.e. Indoor - APD - Saturday Afternoon Live) - I don't like the 'chip' format for title.
   1. If any special days, after the normal weekly schedule table, lets have a little space, then make what is basically the home 'banner' strip (but only 100% width of page content, not entire width of rendered page and their margins.  So navy blue, green square and title of {Program} Special Days
   2. Then just render a 'table' for each special day where the 'header' is like the header of normal weekly except I want font bold for day name and normal for (see notes below for details) and it should span 100% width so no wrapping in one column.
   3. Then the 'data rows' of grid are same as normal scheduling...col 1/day bold, then cols line up with cols above (make sure they exactly match - not sure if sep tables would cause difficulty and we should only have one table but diff style for special day banner with 100% width and day header so that day cols line up or what).
5. On bookings, for members, it shows the 'paid' icon still.  Which is fine, but for members, tooltip should be 'Not paid.  Account will be charged.'  and guests shoudl be 'Not paid. Collect before court time.'
6. Booking Logging - I was told this: Logging: removing a player, a cheaper rate or deleting a booking is recorded. Shortening a booking or dropping one of its courts is not, and there's no screen to read the record yet.
   1. I want you to add logging for the ones mentioned that are missing.
7. What's New - When promoting an event, in the grid of /what-new page, put a chip after the title {dot} year of '{icon} Promotion', and same in title when editing existing, put same chip after the title, What's New: {title} '{icon} Promotion'
8. This Week at RTC
   1. If 'event' is happening, before the title, lets put the event 'icon' (theme or default tennis ball) before the title.  Same size as font.  Events should have one more line under the hours with 'See Details' link taking you to event.
   2. If closure, want to put calendar icon (navy blue font with 'green' square background ONLY for icon - just for a little more call out)
9. Importer Changes
   1. Demo - The demo is on 12/15 - change importer to put sample closing in morning for court maintenance on that day (until I say differently) so I can import now and demo is good to go and I don't need to worry about importing morning of.
   2. Closing Sample - The 12/15 sample is good enough for closing - remove the other sample exclusion, I'll discuss later about doing one live during the demo.
   3. Remove - PROMOTION and image for Christmas Party, leave event, but during demo I'm going to promote it. (see question below about this before removing)
   4. Remove - Fall Shout Out! update (leave images already imported), during demo I'll add this update.
   5. Change APD to have banner
      1. Text: Drop in even if not scheduled for current session!
Link Text: Call for availability (507) 288-4851
Link: tel:5072884851
10. Events - by default, I do NOT want Thumbnail image for an event occurence to be included in 'gallery' of photos for event.  They may start using flyers for thumbnails...so same logic currently for everything regarding images (I think there is some 'use last year' or something when nothing there??) but just do NOT include thumbnail from event in 'This Year's Photos'.  They have to manualuly assign to media AND thumbnail if they want it in both locations.
11. In the 'this week at section' (I want a bigger callout for events coming up)
   1. I'm thinking of just another 'accent top border' under current table then a title of Tomorrow (or Today) if happening on those dates and it would look like the 'coming up' version in events page but a little different.
   2. Since only one event per day, I don't want a big waste of white space.  I think we put image on left, and 'info' on right.  If you need a design skill use it, but show me your best rendering keeping with theme of site and utilizing space correctly.
   3. When event is tomorrow or today, I think we automatically remove any associated promotion from 'What's New' as well.
12. Continuing with events in this week at...if any events happened in the last *week* AND there are either photos or 'how it turned out', lets do the accent border again, title of 'We Had a Blast!' and basically show the 'Earlier This Year' view of one event, but more like the 'Tomorrow' mentioned above.  First photo (or event thumbnail) on left and how it turned out on right.  If no photo or thumbnail, just make how it turned out full width


Questions:

1. When Promoting Events  - it has from/until dates.  Is Until really the max of user input and date of event?
2. When I go to events page, why are Rochester City Championships and Turkey Tennis disabled?  Looking in admin, both have a 2026 occurrence.
3. Remind me diff between one-time event and recurring event - do we just drop one-time and everything is recurring 'enabled' but if one time it only adds one event?  Or is 'one time event' just a short cut to doing that?  What if I wanted to make a second occurrence after I made a 'one time' event?  Maybe a simple 'Add Event' button instead of two, but I want to hear logic/reasoning/comparison before I decide.
4. I added a label to ADP Drop Ins - but no text, so it is just showing image and clicking it shows image.  Where would label go normally for 'update'?
5. If they wanted 'flyer type' image for thumbnail of event and wanted it fully shown, how big can the image be?

After we get all this done, I'll work with you on updating presentation script.  I've changed my direction again.  Needs to focus on 'freshness' (events, updates, 'this week at' section, etc. - and court reservations - I only have 1hr before staff has to work again, so need to keep it tight showing 'updated look' - they'll like that, I should show programs, but rest is only a cursory glance and they can explorer when I publish.  I have ideas on 'updates' I want to demo, and I'll discuss those when finished.

-----

1. (see notes below for details) - make that regular case instead of caps, reduce padding above navy bar by 50%
2. 'Today'
	- Change round robin to import on 12/16 so it is 'tomorrow' during demo
	- Remove tennis ball date in this view, we have date in info
	- In all tennis balls, I think you broke this, maybe not, but now the font of date is sitting BEHIND the white seam lines of tennis ball, date needs to have highest zorder in all views
	- I want to reduce height of image by 50% (keep ratio) - so width of content is goign to grow, let me see that.
	- Remove the 'on now' green chip, we have date/time in title.
	- Leave 'banner' for auto hide logic when event is happening.
3. Event Promotions
	- Remove 'Show After' - we have draggers, so don't need this here cluttering interface.
	- I think we just remove Show Until for event promotions - it goes until day before event.  And state that as a call out 100% width on row after input row of 'event' and 'show from'.
4. Event Thumbnails - Under the picker, put a callout text stating limitation for full view, needs 3:2 ratio for example... something along those lines.
5. One Time/Recurring Event - I want it simply 'Add Event' but I don't think we need/have conditional UI's...just always have the UI of recurring event.  Do you see problem with that?

----

1. Admin dashboard...it just doesn't look right...leave table on top, but lets put a little more padding after table and a blue accent border like on home page esections before summary of 'whats on site' and put a title of 'What Is Currently On Site'.  Chnage 'Live in What's New' to just 'What's New'
2. From Admin Events Page - in the '...' menu for an event that is eligible, add a '{icon} Promote Event' menu that navigates directly to the 'promotion' management page for an event defaulting the event picker.
3. Promotion, when I said 'call out' I just meant muted text under inputs (like we do for info on Additional Notes), remove blue alert and just put muted callout.
4. Theme - The halloween theme 'Entries closed Oct 28' text is weird baby blue type color.  Make it just a normal muted gray I think.  Is blue needed anywhere for color contrast in other renderings?
5. Yes remove 'show after' on plain updates.
6. I thought there was a ?date= and ?at= querystring somewhere.  Can we make it so that if content editor user is logged in we support those as well so I can show diff things?

----

'Last Week'

* Maybe just themed events...the theme top accent border is rendered, good, but I want it to align with top of thumbnail image as well.
* All last week - put a '+N' chip on thumbnail for however many more images are avail and remove the see all photos button.  Thumbnail click still shows image viewer inline, clicking title goes to event
* Title - may be halloween theme issue - make sure to vert bottom align the title and date and then vert middle those with the icon.


This Week

* Icons and titles for events look good, but the icon and title for closure, those need to vert middle align with icon.
* On the upper right MMMM dd-dd, {site}, I think we need to show > chevron navigator to next week, only supporting one week forward.  So maybe a ?thisweek=next qs?  Not sure how you want to implement.  But need > for next, then < before date to return back to current.
* Program Short Name - I think that needs to be used in the 'This Week' display as well.


Importer (Demo) - the sample closure needs to be 8-830 or 1hr long, I can see it on booking page anywhere since can only reserve 8am onward

Admin Site Dashboard - move Programs to be second in the list.

----

no border on > < this week nav buttons, just pointer nav, or it could be bold 'gray' then hover navy would look good I think

Pretty bad render of court when closing overlapped.  Was it cancelled in first hour or not yet?  What happens when I make a closing manually and it overlaps.  Does it prompt to close or does it auto close and we simply have prob b/c of 'demo' importer.

In any case, we need to show the edit icon, and 'first line(s)' with '...' support on whatever is visible.  Additionally clicking anywhere in booking chip should trigger the 'icon button' click.  Think I had this before, but I think that will be common action.  So drag pionter sill ok on reservation/private, but 'clicking' still just triggers the edit button click (for series, obvious shows the next menu)

You can reimport db to make it clean again, I did some demo edits.

----

Notifications...

1. To be like payment needed, no bullets, just list of cancellations VERT stacked.  I think payment needed might got back to back.
2. Format: {title} {crt}, {time} (crt/time in small text like payment needed) - title is PCT name, 'Reservation', 'Private w/{name}', 'Program Name'
3. Under title indented (hanging if wraps) {name} ({phone}) and put {dot} separated.  For Reservation and PCT we should be able to list members (and phones).  Privates will be up to instructor to notify.  In case you didn't incldue guests in listing, they need to be listed too so we can try to figure out how to notify.
4. Make sure to put at least one person to call with a phone in db to diplay that.


Misc Tweaks:

Bookings CSV

* Want to add 'Booked By' and 'Booked On' columns at the end of the report.  So we need to record those fields.  Booked by only needs to be the 'Name'


Mobile View - don't show 'callout panel' for a site if it is closed for the season.  Not worth it.


----