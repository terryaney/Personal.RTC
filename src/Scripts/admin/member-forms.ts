import { syncPickers } from "../shared/picker.js";

export function startMemberForms(): void {
	for ( const host of document.querySelectorAll<HTMLElement>( "[data-member-activity]" ) ) {
		const results = host.querySelector<HTMLElement>( "[data-activity-results]" )!;
		const error = host.querySelector<HTMLElement>( "[data-activity-error]" )!;
		const retry = host.querySelector<HTMLButtonElement>( "[data-activity-retry]" )!;
		let pending = false;
		let requested = host.dataset.memberActivity!;
		const load = async ( url: string, focus = false ): Promise<void> => {
			if ( pending ) return;
			pending = true;
			requested = url;
			error.hidden = true;
			retry.disabled = true;
			results.setAttribute( "aria-busy", "true" );
			const buttons = [ ...results.querySelectorAll<HTMLButtonElement>( "[data-activity-page]" ) ].map( button => ( { button, disabled: button.disabled } ) );
			for ( const { button } of buttons ) button.disabled = true;
			try {
				const response = await fetch( url, { cache: "no-store", redirect: "error" } );
				if ( !response.ok ) throw new Error( `Activity request failed: ${response.status}` );
				results.innerHTML = await response.text();
				if ( focus ) results.querySelector<HTMLElement>( "[data-activity-summary]" )!.focus();
			} catch {
				results.querySelector( "[data-activity-loading]" )?.remove();
				error.hidden = false;
			} finally {
				pending = false;
				retry.disabled = false;
				results.setAttribute( "aria-busy", "false" );
				for ( const { button, disabled } of buttons ) button.disabled = disabled;
			}
		};
		host.addEventListener( "click", e => {
			const button = e.target instanceof Element ? e.target.closest<HTMLButtonElement>( "[data-activity-page]" ) : null;
			if ( button?.dataset.activityPage && !button.disabled ) void load( button.dataset.activityPage, true );
		} );
		retry.addEventListener( "click", () => { void load( requested, true ); } );
		void load( requested );
	}

	for ( const form of document.querySelectorAll<HTMLFormElement>( "[data-list-filter]" ) ) {
		const input = form.querySelector<HTMLInputElement>( "[data-list-query]" )!;
		const clear = form.querySelector<HTMLAnchorElement>( "[data-list-clear]" )!;
		input.addEventListener( "input", () => { clear.hidden = input.value.length === 0; } );
		clear.addEventListener( "click", e => {
			e.preventDefault();
			input.value = "";
			form.requestSubmit();
		} );
	}

	for ( const line of document.querySelectorAll<HTMLElement>( "[data-membership-line]" ) ) {
		const noCharge = line.querySelector<HTMLInputElement>( "[data-member-no-charge]" )!;
		const member = line.querySelector<HTMLInputElement>( "[data-simple-member]" );
		if ( member ) {
			const update = () => { noCharge.disabled = !member.checked; };
			member.addEventListener( "change", update );
			update();
			continue;
		}
		const due = line.querySelector<HTMLSelectElement>( "[data-membership-due]" )!;
		const primary = line.querySelector<HTMLSelectElement>( "[data-membership-primary]" )!;
		const view = line.querySelector<HTMLAnchorElement>( "[data-primary-view]" )!;
		const table = line.querySelector<HTMLElement>( "[data-household-table]" );
		const placeholder = primary.options[ 0 ];
		const update = () => {
			const household = due.selectedOptions[ 0 ]?.dataset.household === "true";
			noCharge.disabled = due.value === "";
			for ( const option of primary.options ) {
				option.hidden = option.dataset.due !== undefined && option.dataset.due !== due.value;
				option.disabled = option.hidden;
			}
			if ( !household || primary.selectedOptions[ 0 ]?.disabled ) primary.value = "";
			primary.disabled = !household;
			if ( table ) table.hidden = !household || primary.value !== "0";
			placeholder.text = ( household ? placeholder.dataset.primaryText : placeholder.dataset.noneText )!;
			const url = primary.selectedOptions[ 0 ]?.dataset.url;
			view.hidden = !url;
			if ( url ) view.href = url;
			else view.removeAttribute( "href" );
			syncPickers();
		};
		due.addEventListener( "change", update );
		primary.addEventListener( "change", update );
		update();
	}
}
