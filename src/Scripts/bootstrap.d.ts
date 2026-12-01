/** The parts of Bootstrap 5.3's bundle (`window.bootstrap`, loaded by a classic script before the admin modules) that the admin scripts use. */
declare namespace bootstrap {
	interface PopperConfig {
		strategy?: "absolute" | "fixed";
		[ option: string ]: unknown;
	}

	interface DropdownOptions {
		autoClose?: boolean | "inside" | "outside";
		popperConfig?: PopperConfig | ( ( defaultConfig: PopperConfig ) => PopperConfig );
	}

	class Dropdown {
		static getOrCreateInstance( element: Element, options?: DropdownOptions ): Dropdown;
		show(): void;
		hide(): void;
		update(): void;
	}

	class Modal {
		static getOrCreateInstance( element: Element ): Modal;
		show(): void;
		hide(): void;
	}

	class Toast {
		constructor( element: Element, options?: { delay?: number } );
		static getOrCreateInstance( element: Element ): Toast;
		static getInstance( element: Element ): Toast | null;
		show(): void;
		hide(): void;
		dispose(): void;
	}

	class Carousel {
		static getOrCreateInstance( element: Element ): Carousel;
		to( index: number ): void;
	}

	class Offcanvas {
		static getOrCreateInstance( element: Element ): Offcanvas;
		show(): void;
		hide(): void;
	}

	class Alert {
		static getOrCreateInstance( element: Element ): Alert;
		close(): void;
	}

	class Tooltip {
		static getOrCreateInstance( element: Element ): Tooltip;
		show(): void;
		hide(): void;
		enable(): void;
		disable(): void;
	}

	interface PopoverOptions {
		trigger?: string;
		placement?: "top" | "bottom" | "left" | "right" | "auto";
		html?: boolean;
		customClass?: string;
		title?: () => Element;
		/** An empty string keeps the popover from opening. */
		content?: () => Element | string;
	}

	class Popover extends Tooltip {
		constructor( element: Element, options?: PopoverOptions );
		static getOrCreateInstance( element: Element ): Popover;
		static getInstance( element: Element ): Popover | null;
		/** The popover's element while it's shown, else null. Not in Bootstrap's documented API. */
		tip: HTMLElement | null;
	}
}
