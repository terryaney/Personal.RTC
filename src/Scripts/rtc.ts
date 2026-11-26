import { startClubPhotos } from "./rtc/club-photos.js";
import { startPhotoViewer } from "./rtc/photo-viewer.js";
import { startBanners } from "./shared/banner.js";
import { startSubmenus } from "./shared/submenu.js";

startSubmenus();
startBanners();
startClubPhotos();
startPhotoViewer();
