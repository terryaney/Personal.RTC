# RTC: what Terry owes

Refreshed 2026-11-22 (twenty-eighth pass). This is the only list of what's waiting on Terry. Write answers after the arrows; at the start of the next session Claude moves each answer into the decision log named on the item, clears this file and refills it (RTC-00, "Review cycle"). It says what was built and where, never whether it's committed.

**Last review's answers were recorded in:** RTC-03 (the stage 2 follow-ups confirmed, the group chip's text centred), RTC-05 patterns 14 (page-bar chip padding) and 18 (the textarea drag confirmed).

## Waiting on you
1. **Program editor in steps, prototype** (`Prototypes/admin-program-steps.html`, `http://localhost:5070/.vscode/Prototypes/admin-program-steps.html` with the `prototypes` launch config; RTC-03, RTC-05 pattern 22). Its side panel lists how it works and five things to decide (finishing leaves it Disabled or offers Save and Enable; no preview on a level's Description; an empty schedule doesn't make the program Incomplete; schedule order; Leave replacing Cancel). Iterate on it, then answer each → 

Don't see any questions to 'answer each', but here is my review.

First, remind me, you implemented so each step's 'Save and Continue' is really a save to db right?  Everything on a page is in memory/inputs on page until save?  For all my 'want grid back' below, I assume we can just hold everything in memory, or each row renders 'hidden inputs' that are always there and are the 'data store' for data until save.  It's just too busy/intimidating to have all the controls screaming at you when they are going to edit 'once in a while' after we get annual import working.  I just don't want to overwhelm them on first presentation.

BEFORE ANY WORK, REVIEW MY REQUESTS AND GIVE ME LEVEL OF EFFORT OR ANY CONCERNS AND THEN I'LL DECIDE. I REALIZE I MIGHT HAVE ADDED BACK ALL/MOST/SOME OF THE CODE I ELIMINATED WITH THIS DIRECTION CHANGE, BUT I'M FOCUSED ON NAILING THE UI.

1. I want Levels grid back like it was.  Clicking edit can expand a row in place replacing labels with inputs.  I do want Description / Preview as markdown with buttons for formatting and data keys.
	- Row 1: Name, Short Name 40%/40% then have an inline Cancel / Done button anchored right.
	- Row 2: Description / Preview as markdown with formatting buttons and data keys, spanning full width.
	- Can only delete via row menu when NOT in edit mode (no delete button).  Other rows dim (no drag, menu functionality) while one is in edit mode - no add Level either.
	- After save, grid table gets undo button.  Deleting Level strikes through indicating delete and gets undo button until final save.
2. Sessions Page
	- Again, want old grid back for 'Sessions' with edit menu, delete menu, etc. like Levels.  Remove the 'Delete {schedule}' button.  No gripper drag here as dates sort on save.  Trying to figure out where I want the Cancel / Done buttons for inline editing in this mode - I thinking we can tighten up date controls a little bit, maybe it is more like 'weekly hours' where + button shows controls for dates and then we just render a single tigher chip (this eliminates need for remove button and also makes things standard/familiar - I think this is better option) and padding between Dates and Skipped seems a little bit, maybe making these we can get Cancel / Done buttons in there or even stacking Cancel / Done vertically at the end.
	- Sessions timeline, remove padding between section divider bar and the timeline
	- For Session's 'Additional Notes' ... start off with text link like others "+ Add Additional Notes", clicking it expands for standard Notes / Preview.  When ever session enters edit mode, if notes blank, should always render the link instead of empty inputs.
	- Is timeline not fully functional?  I looked at Instructional Leagues and it has skip dates but there aren't holes in the timeline
	- Again, on Instructional Leagues, Skipped has:
		- {From} to {To} then TWO delete X buttons
		- {From} to {To} then ONE delete X button
		- What's up with the 2 delete X, I think I just want a danger Remove text link instead.
	- Rename Sessions step to Schedules
	- I'm also thinking of starting with a Schedule's grid but will decide after seeing all these changes.
3. Weekly Hours looks good.  Based on what I decide for 'Schedules' grid - I'm leaning no after seeing how you did hours, but I'll probably change the default bootstrap tabs after I see my changes in place if you continue with them.

3. Note For Admin Pages in general
	- All TEXT links should be rtc-navy, no text underline, but bold (except for dashboard) and pointer hover.  This includes headers {Parent}: link, key font weight for that.  Remove links are working how I want.  If I say danger text link, that is what I want.
	- Primary button color should be rtc-navy

Your Decisions To Make in Prototype:
1. Offer Save and Enable button as well.
2. Discussed above.
3. Ok to leave schedule off...lets add a full width warning callout in the Programs grid under all the cols for that program (left aligns with name (not gripper or button) and right runs to right edge of 'last updated' col) that lists any schedules with no class time and will not be displayed.  This replaces your 'Incomplete' chip idea I think.
4. Schedule orders - ok with what you said, but as I said above, I will want to re-evaluate after I see above changes and what I decide for 'Schedule rendering/selecting'.
5. Yes, Leave is ok. 

**Claude's evaluation (2026-11-22):** all doable. Each step's Save and Continue posts its one form and saves to the database; until then rows carry hidden inputs, as the built editor does. Coming back: grids with hidden-input rows, New/Edited/Deleted states with strike-through and Undo (Undo after Done, not after Save), row menus, inline Cancel/Done. Still gone: the view switch and `#` URLs, separate level and session views, two forms on one page, leave-view prompts, scroll restoring; `program-editor.ts` ends roughly 25–30% smaller. The timeline never drew skipped days (built editor too); draw them as gaps. The two X buttons were the skipped row's Remove and the session's Remove on the same line; both go with chips and the row menu. The Programs grid callout row must move with its program when dragged.
→ **Terry (2026-11-22):**
1. rtc-navy as Bootstrap's primary everywhere (buttons, outline buttons, focus rings, checkboxes, active tabs).
2. While a row is in edit, every other control on the page is disabled (other rows, row menus, Add, steps bar, schedule tabs, Save, Leave) until that row's Cancel or Done; browser Back is accepted as losing edits.
3. The Programs grid callout also says why a program is incomplete (no levels, no weekly hours), not only schedules with no class time.
4. Save and Enable on the last step only.
5. **Skip another prototype round: build directly** (Claude's call), then small iterations.

2. **Group chip text centred** (RTC-03, RTC-05 pattern 14): the page bar's chips (the program's group, Maintenance) have a little less padding above the text than below (`.admin-page-head .admin-chip` in `admin.css`), since Segoe UI sat the text about 1px low. Look OK? → Yes

## Next from Claude (in this order)
1. **Program editor walk-through, one step at a time with Terry** (RTC-03, RTC-05 pattern 22), before more building. Claude asks each step, records the answer, then moves on:
   1. **Views:** should the bar's switch become **Details | Levels | Schedules**, moving Level Descriptions out of Details? Do Details and Levels keep one Save, or does each view save itself as schedules do? Claude's lean: Levels as its own view, still saved with Details' Save, since a level's key and Weekly Hours columns depend on it.
      → **Terry (2026-11-22):** maybe a guided steps bar instead: Details, Levels, Sessions, Weekly Hours, each saved before moving on (Leave / Save and Continue), to streamline the UI and drop some client state; multiple schedules need thought. **Claude's proposal (to answer):** four steps, each its own page and form with one Save; schedule tabs on Sessions and Weekly Hours only when a program has two or more (Name and Take Note List at the top of Sessions; **+ Add Schedule** there); levels and sessions edited inline as plain rows (no child views, Done or Undo); steps linear when adding, clickable once saved; a new program saved Disabled until it has a level and a session. Prototype it in `Prototypes/admin-programs.html` before reworking the built editor.
      → **Terry (2026-11-22):** prototype it. When editing, the steps are clickable (no Save and Continue through a step that needs no change). A program saved before every step is complete stays Disabled. Terry will iterate on the prototype's schedules, sessions and hours.
   2. **A level added later:** today every level is a Weekly Hours column in every schedule as soon as it's saved, showing "No class" until times are added, and a level with no times is left off that schedule on the public page. Keep that, or ask which schedules get the new column?
   3. **Session order:** drop dragging and keep sessions sorted by their first date? Claude's lean: yes. *In the steps prototype: sorted on Save, no drag.*
   4. **Overlap:** should Done also warn, without blocking, when a session overlaps another? Should one Save cover the whole program instead of a Save per schedule? *In the steps prototype: no Done; overlap checked on the Sessions step's Save, one Save per step covering every schedule.*
   5. **Then build** the steps editor directly (no further prototype round, Terry 2026-11-22) with Terry's item 1 review above, replacing the one-page editor (pattern 22 updated).
2. **Mark-done prompt after child edits** (RTC-05 pattern 21): the section remembers that a child row was saved, and leaving the section shows "Mark {Section} Done?" once without stopping the navigation; a section page with its own Save asks after that Save and clears the flag. To discuss, then build.
3. **Court Rate Description as staff text** (RTC-07 log 2026-11-22): markdown with value tokens, the Text and Preview editor on the rate page, History text cards, and the use scan.
4. **AI brochure extraction** (RTC-12): the prompt (JSON, built per site from the draft's rows, programs included), the dashboard's AI button and row menu entries, the upload's review dialog, and the import report and values-to-correct report as `.md` files next to the draft (`rtc.draft.{site}.md`), viewable on the site and downloadable until Apply or Discard.

## Later (not blocking)
- **Media management:** its own planning session, delayed as long as possible (RTC-03 Media). It brings uploads (photos, documents, an event's entry form), folders, and which images the picker lists first.
- **Public page usage cards:** titled "{Page Title} · {url}" for a value used on a public page (RTC-05 pattern 19).
- **Preview of a draft** on the public site, once the public pages exist (RTC-12).
- **Public pages** get kat-frontend-design prototypes first (RTC-00); the Indoor page takes the Court Time copy inline (dropping `Pages/Indoor/_CourtTime.cshtml`) and the service pages their approved copy from RTC-11, through pattern 19's helpers. A page shared by both sites puts `{site}` in its route. The home page starts the banner fade with `Scripts/shared/banner.ts`; Find a Program and the Programs menu read `CurrentSeason` (`Infrastructure/CurrentSeason.cs`).
- **Scroll position after a save:** the program editor keeps each view's scroll on the page; after a Save that posts and redirects, it returns to the view's top.
- `Pro.Bio` uses the staff text editor when its admin page is built, marked `[Markdown]` and added to the use scan (`DataValues.LoadUsesAsync`). `Update.Body`, `Event.Body` and the program texts are done.
- Staff help pages, one per admin page, once the admin pages settle (RTC-03).
- **Event galleries:** 10 to 30 photos per occurrence (`Photo.EventOccurrenceId`), uploaded once media management exists; maybe a home page "recent activity" carousel drawn from events that allow it (Terry, 2026-11-21; to design).
- Pro Shop and Birthday Parties photos: placed once those pages exist (RTC-07, 2026-11-16).
- The club's questions (RTC-10) and its page-by-page review (RTC-09) wait until the public site is in beta and you've reviewed it.
- A member list for bookings (RTC-04) may start as a fake list behind the picker, with free text for guests.
- Picker extras when a page needs them: groups with headers, multi-select, icons, typed text (RTC-05 pattern 14).
- `/admin/lessons` reuses the price-group layout, one page per service (RTC-03).
