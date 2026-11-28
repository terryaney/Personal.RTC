import { startClubPhotos } from "./rtc/club-photos.js";
import { startEventLists } from "./rtc/event-list.js";
import { startPhotoViewer } from "./rtc/photo-viewer.js";
import { startBanners } from "./shared/banner.js";
import { startSubmenus } from "./shared/submenu.js";
import { startShowLess } from "./shared/show-more.js";
import { startFlyers } from "./shared/flyers.js";
import { startCourtRefresh } from "./rtc/court-refresh.js";
import { startCourtPager } from "./rtc/court-pager.js";

startSubmenus();
startBanners();
startClubPhotos();
startPhotoViewer();
startEventLists();
startShowLess();
startFlyers();
startCourtRefresh();
startCourtPager();
