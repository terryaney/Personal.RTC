document.querySelector( "[data-form-errors]" )?.scrollIntoView( { block: "end", behavior: "instant" } );

// Rows in a [data-rows] list are renumbered after every add or remove so model binding sees indexes 0..n-1.
( () => {
	const renumber = container => {
		container.querySelectorAll( ":scope > [data-row]" ).forEach( ( row, i ) => {
			row.querySelectorAll( "[name], [id], [for], [aria-labelledby]" ).forEach( element => {
				for ( const attribute of [ "name", "id", "for", "aria-labelledby" ] ) {
					const value = element.getAttribute( attribute );
					if ( value ) {
						element.setAttribute( attribute, value.replace( /\[(\d+|__i__)\]/, `[${i}]` ).replace( /_(\d+|__i__)__/, `_${i}__` ) );
					}
				}
			} );
		} );
	};

	document.addEventListener( "click", e => {
		const add = e.target.closest( "[data-add-row]" );
		if ( add ) {
			const container = document.getElementById( add.dataset.addRow );
			const template = container.querySelector( ":scope > template" );
			container.insertBefore( template.content.cloneNode( true ), template );
			renumber( container );
			container.querySelector( ":scope > [data-row]:last-of-type input" )?.focus();
			return;
		}
		const remove = e.target.closest( "[data-remove-row]" );
		if ( remove ) {
			const container = remove.closest( "[data-rows]" );
			remove.closest( "[data-row]" ).remove();
			renumber( container );
		}
	} );
} )();

// Typing, pasting or dropping anything a data-number box can't hold puts the previous value back.
( () => {
	const patterns = {
		money: /^\d[\d,]*(\.\d{0,2})?$|^\.\d{0,2}$|^$/,
		percent: /^\d*(\.\d{0,2})?$/,
		whole: /^\d*$/
	};
	let last = null;

	document.addEventListener( "beforeinput", e => {
		const box = e.target;
		if ( box instanceof HTMLInputElement && box.dataset.number in patterns ) {
			last = { box, value: box.value, start: box.selectionStart, end: box.selectionEnd };
		}
	} );

	document.addEventListener( "input", e => {
		const box = e.target;
		const pattern = box instanceof HTMLInputElement ? patterns[ box.dataset.number ] : null;
		if ( !pattern || pattern.test( box.value ) || last?.box !== box ) {
			return;
		}
		box.value = last.value;
		box.setSelectionRange( last.start, last.end );
	} );
} )();

( () => {
	const printable = e => e.key.length === 1 && e.key !== " " && !e.altKey && !e.ctrlKey && !e.metaKey;
	let count = 0;

	const build = select => {
		const host = document.createElement( "div" );
		host.className = "dropdown admin-picker";
		host.innerHTML = '<button type="button" class="form-select admin-picker-toggle" data-bs-toggle="dropdown" aria-haspopup="listbox" aria-expanded="false"><span></span></button>'
			+ '<div class="dropdown-menu admin-menu admin-picker-menu" role="listbox"></div>';
		const toggle = host.firstElementChild;
		const text = toggle.firstElementChild;
		const menu = host.lastElementChild;
		const optional = select.dataset.picker === "optional";

		const addItem = ( option, before = null ) => {
			const item = document.createElement( "button" );
			item.type = "button";
			item.className = "dropdown-item";
			item.tabIndex = -1;
			item.disabled = option.disabled;
			item.dataset.value = option.value;
			item.setAttribute( "role", "option" );
			item.innerHTML = '<span class="admin-picker-dot" aria-hidden="true"></span><span class="admin-picker-label"></span>';
			item.lastElementChild.append( option.text );
			if ( option.dataset.note ) {
				const note = document.createElement( "small" );
				note.className = "admin-picker-note";
				note.textContent = option.dataset.note;
				item.lastElementChild.append( note );
			}
			item.setAttribute( "aria-selected", option.value === select.value );
			menu.insertBefore( item, before );
			return item;
		};

		for ( const option of select.options ) {
			if ( option.value === "" && !optional ) {
				continue;
			}
			addItem( option );
			if ( option.value === "" && select.options.length > 1 ) {
				menu.insertAdjacentHTML( "beforeend", '<hr class="dropdown-divider" aria-hidden="true">' );
			}
		}

		// The id moves to the button so the label and the error list's links reach it.
		toggle.id = select.id || `admin-picker-${++count}`;
		select.removeAttribute( "id" );
		const label = document.querySelector( `label[for="${toggle.id}"]` );
		if ( label ) {
			label.id ||= `${toggle.id}-label`;
			toggle.setAttribute( "aria-labelledby", `${label.id} ${toggle.id}` );
			menu.setAttribute( "aria-labelledby", label.id );
			label.addEventListener( "click", e => {
				e.preventDefault();
				toggle.focus();
			} );
		}
		if ( select.classList.contains( "input-validation-error" ) ) {
			toggle.classList.add( "input-validation-error" );
			toggle.setAttribute( "aria-invalid", "true" );
		}
		toggle.disabled = select.disabled;

		select.after( host );
		select.hidden = true;
		const dropdown = bootstrap.Dropdown.getOrCreateInstance( toggle );
		const items = () => [ ...menu.querySelectorAll( "[role=option]:not(:disabled):not([hidden])" ) ];

		// data-picker-search (its placeholder) adds a box that filters the options by every word typed.
		let search = null;
		if ( select.dataset.pickerSearch ) {
			const box = document.createElement( "div" );
			box.className = "admin-picker-search";
			search = document.createElement( "input" );
			search.type = "search";
			search.className = "form-control form-control-sm";
			search.placeholder = select.dataset.pickerSearch;
			search.setAttribute( "aria-label", select.dataset.pickerSearch );
			search.autocomplete = "off";
			box.append( search );
			menu.prepend( box );
			menu.insertAdjacentHTML( "beforeend", '<div class="admin-picker-none" hidden>No matches.</div>' );
			const none = menu.lastElementChild;

			// data-picker-more (a handler URL taking ?q=) is set when the list leaves images out: after a pause in typing, a search asks it and merges in what's missing.
			const moreUrl = select.dataset.pickerMore;
			const searched = new Set();
			let timer = 0;

			const filter = () => {
				const words = search.value.toLowerCase().split( /\s+/ ).filter( Boolean );
				let shown = 0;
				menu.querySelectorAll( "[role=option]" ).forEach( item => {
					const match = words.every( word => item.textContent.toLowerCase().includes( word ) );
					item.hidden = !match;
					shown += match ? 1 : 0;
				} );
				return { words, shown };
			};

			const ask = async query => {
				searched.add( query );
				const found = await fetch( `${moreUrl}&q=${encodeURIComponent( query )}` ).then( r => r.ok ? r.json() : [], () => [] );
				for ( const image of found ) {
					if ( [ ...select.options ].some( o => o.value === image.path ) ) {
						continue;
					}
					const option = new Option( image.fileName, image.path );
					if ( image.caption ) {
						option.dataset.note = image.caption;
					}
					option.dataset.thumb = image.thumb;
					select.add( option );
					addItem( option, none );
				}
				if ( search.value.trim().toLowerCase() === query ) {
					none.hidden = filter().shown > 0;
					none.textContent = "No matches.";
				}
			};

			search.addEventListener( "input", () => {
				clearTimeout( timer );
				const { words, shown } = filter();
				const query = words.join( " " );
				const asking = moreUrl && query.replace( /\s/g, "" ).length >= 3 && !searched.has( query );
				none.textContent = asking ? "Searching the media library…" : "No matches.";
				none.hidden = shown > 0;
				if ( asking ) {
					timer = setTimeout( () => ask( query ), 500 );
				}
			} );

			search.addEventListener( "keydown", e => {
				if ( e.key === "ArrowDown" ) {
					e.preventDefault();
					items()[ 0 ]?.focus();
				}
				else if ( e.key === "Enter" ) {
					e.preventDefault();
					items()[ 0 ]?.click();
				}
			} );
		}

		const sync = () => {
			const chosen = select.selectedOptions[ 0 ];
			text.textContent = chosen?.text ?? "";
			toggle.classList.toggle( "admin-picker-empty", !chosen || chosen.value === "" );
			menu.querySelectorAll( "[role=option]" ).forEach( item => item.setAttribute( "aria-selected", item.dataset.value === select.value ) );
		};

		const choose = value => {
			if ( select.value !== value ) {
				select.value = value;
				select.dispatchEvent( new Event( "change", { bubbles: true } ) );
				sync();
			}
		};

		let typed = "";
		let typedAt = 0;
		// Like a native select: a run of keys matches a prefix, one key repeated cycles its matches.
		const typeAhead = ( key, open ) => {
			const now = Date.now();
			typed = now - typedAt > 500 ? key.toLowerCase() : typed + key.toLowerCase();
			typedAt = now;

			const list = items();
			const cycling = [ ...typed ].every( letter => letter === typed[ 0 ] );
			const prefix = cycling ? typed[ 0 ] : typed;
			const current = list.indexOf( open ? document.activeElement : menu.querySelector( "[aria-selected=true]" ) );
			const start = cycling ? current + 1 : Math.max( current, 0 );

			for ( let step = 0; step < list.length; step++ ) {
				const item = list[ ( start + step ) % list.length ];
				if ( item.textContent.trim().toLowerCase().startsWith( prefix ) ) {
					open ? item.focus() : choose( item.dataset.value );
					return;
				}
			}
		};

		// Stopped here so Bootstrap's document handler doesn't open the menu on its first item.
		toggle.addEventListener( "keydown", e => {
			if ( e.key === "ArrowDown" || e.key === "ArrowUp" ) {
				e.preventDefault();
				e.stopPropagation();
				dropdown.show();
			}
			else if ( printable( e ) ) {
				e.preventDefault();
				typeAhead( e.key, false );
			}
		} );

		toggle.addEventListener( "shown.bs.dropdown", () => {
			if ( search ) {
				search.value = "";
				search.dispatchEvent( new Event( "input" ) );
				search.focus();
				return;
			}
			( menu.querySelector( "[aria-selected=true]:not(:disabled)" ) ?? items()[ 0 ] )?.focus();
		} );

		menu.addEventListener( "keydown", e => {
			if ( e.target === search ) {
				return;
			}
			if ( printable( e ) ) {
				e.preventDefault();
				typeAhead( e.key, true );
			}
			else if ( e.key === "Home" || e.key === "End" ) {
				e.preventDefault();
				items().at( e.key === "Home" ? 0 : -1 )?.focus();
			}
		} );

		menu.addEventListener( "click", e => {
			const item = e.target.closest( "[role=option]" );
			if ( !item ) {
				return;
			}
			choose( item.dataset.value );
			dropdown.hide();
			toggle.focus();
		} );

		select.addEventListener( "change", sync );
		sync();
	};

	// Bootstrap closes a menu on Escape from a capturing document listener, so this runs first on window: the first Escape only clears the search.
	window.addEventListener( "keydown", e => {
		const box = e.target.closest?.( ".admin-picker-search input" );
		if ( e.key === "Escape" && box?.value ) {
			e.preventDefault();
			e.stopPropagation();
			box.value = "";
			box.dispatchEvent( new Event( "input" ) );
		}
	}, true );

	document.querySelectorAll( "select[data-picker]" ).forEach( build );
} )();

( () => {
	const modalElement = document.getElementById( "confirm-modal" );
	if ( !modalElement ) {
		return;
	}

	const modal = bootstrap.Modal.getOrCreateInstance( modalElement );
	const ok = modalElement.querySelector( "[data-confirm-ok]" );
	let pending = null;
	let returnFocus = null;

	modalElement.addEventListener( "hidden.bs.modal", () => returnFocus?.focus() );

	document.addEventListener( "submit", e => {
		const form = e.target;
		if ( !form.matches( "form[data-confirm]" ) ) {
			return;
		}
		e.preventDefault();
		modalElement.querySelector( "[data-confirm-title]" ).textContent = form.dataset.confirmTitle ?? "Are You Sure?";
		modalElement.querySelector( "[data-confirm-body]" ).textContent = form.dataset.confirm;
		ok.textContent = form.dataset.confirmButton ?? "OK";
		const danger = form.dataset.confirmTone === "danger";
		modalElement.classList.toggle( "admin-modal-danger", danger );
		ok.classList.toggle( "btn-danger", danger );
		ok.classList.toggle( "btn-primary", !danger );
		pending = form;
		returnFocus = form.closest( ".dropdown" )?.querySelector( "[data-bs-toggle]" ) ?? null;
		modal.show();
	} );

	ok.addEventListener( "click", () => {
		modal.hide();
		pending?.submit();
	} );
} )();

// A tbody with data-sort-url reorders by dragging a row's [data-drag] grip, or Alt+↑ / Alt+↓ on it (modelled on KCC Settings).
// Each move posts every row's data-id in the new order; if that fails the page reloads, showing the saved order and the server's message.
( () => {
	const announcer = document.createElement( "div" );
	announcer.className = "visually-hidden";
	announcer.setAttribute( "aria-live", "polite" );
	document.body.append( announcer );

	const rowsOf = body => [ ...body.children ].filter( row => row.matches( "tr[data-id]" ) );

	const save = async ( body, row ) => {
		const rows = rowsOf( body );
		announcer.textContent = `${row.dataset.name} moved to position ${rows.indexOf( row ) + 1} of ${rows.length}.`;
		row.classList.add( "admin-is-arrived" );
		row.addEventListener( "animationend", () => row.classList.remove( "admin-is-arrived" ), { once: true } );
		row.querySelector( "[data-drag]" ).focus( { preventScroll: true } );

		const saved = await fetch( body.dataset.sortUrl, {
			method: "POST",
			headers: {
				"Content-Type": "application/json",
				RequestVerificationToken: document.querySelector( "input[name=__RequestVerificationToken]" )?.value ?? ""
			},
			body: JSON.stringify( rows.map( r => Number( r.dataset.id ) ) )
		} ).then( response => response.ok, () => false );

		if ( !saved ) {
			location.reload();
		}
	};

	// The row floats under the pointer while a placeholder shows where it will land; the order changes only on release.
	const drag = ( grip, event ) => {
		const body = grip.closest( "tbody" );
		const moved = grip.closest( "tr" );
		const from = rowsOf( body ).indexOf( moved );
		const others = () => rowsOf( body ).filter( row => row !== moved );
		event.preventDefault();

		const rect = moved.getBoundingClientRect();
		const offset = event.clientY - rect.top;
		const isTableRow = getComputedStyle( moved ).display === "table-row";
		const widths = [ ...moved.children ].map( cell => cell.getBoundingClientRect().width );

		const placeholder = document.createElement( "tr" );
		placeholder.className = "admin-drag-placeholder";
		placeholder.innerHTML = `<td colspan="${moved.children.length}"></td>`;
		placeholder.firstChild.style.height = `${rect.height}px`;
		moved.before( placeholder );

		moved.classList.add( "admin-is-dragging" );
		Object.assign( moved.style, { width: `${rect.width}px`, left: `${rect.left}px`, top: `${rect.top}px` } );
		// A fixed table row loses its column widths, so its cells keep the ones they had.
		if ( isTableRow ) {
			moved.style.display = "table";
			[ ...moved.children ].forEach( ( cell, i ) => { cell.style.width = `${widths[ i ]}px`; } );
		}
		document.body.classList.add( "admin-dragging" );
		grip.setPointerCapture( event.pointerId );

		let y = event.clientY;
		const place = () => {
			moved.style.top = `${y - offset}px`;
			const next = others().find( row => {
				const box = row.getBoundingClientRect();
				return y < box.top + box.height / 2;
			} );
			if ( !next ) {
				( others().at( -1 ) ?? moved ).after( placeholder );
			}
			else if ( placeholder.nextElementSibling !== next ) {
				next.before( placeholder );
			}
		};

		let frame = 0;
		const autoScroll = () => {
			const top = document.querySelector( "header" ).getBoundingClientRect().bottom + 24;
			const bottom = innerHeight - 24;
			const speed = y < top ? -Math.min( 18, ( top - y ) / 3 + 3 ) : y > bottom ? Math.min( 18, ( y - bottom ) / 3 + 3 ) : 0;
			if ( speed ) {
				window.scrollBy( { top: speed, behavior: "instant" } );
				place();
			}
			frame = requestAnimationFrame( autoScroll );
		};
		frame = requestAnimationFrame( autoScroll );

		const pointerMove = e => {
			y = e.clientY;
			place();
		};

		const finish = commit => {
			cancelAnimationFrame( frame );
			grip.removeEventListener( "pointermove", pointerMove );
			grip.removeEventListener( "pointerup", up );
			grip.removeEventListener( "pointercancel", cancel );
			grip.removeEventListener( "keydown", escape );
			if ( grip.hasPointerCapture( event.pointerId ) ) {
				grip.releasePointerCapture( event.pointerId );
			}

			if ( commit ) {
				placeholder.before( moved );
			}
			placeholder.remove();
			moved.classList.remove( "admin-is-dragging" );
			for ( const property of [ "top", "left", "width", "display" ] ) {
				moved.style.removeProperty( property );
			}
			[ ...moved.children ].forEach( cell => cell.style.removeProperty( "width" ) );
			document.body.classList.remove( "admin-dragging" );

			if ( rowsOf( body ).indexOf( moved ) !== from ) {
				save( body, moved );
			}
			else {
				grip.focus( { preventScroll: true } );
			}
		};

		const up = () => finish( true );
		const cancel = () => finish( false );
		const escape = e => {
			if ( e.key === "Escape" ) {
				e.preventDefault();
				finish( false );
			}
		};

		grip.addEventListener( "pointermove", pointerMove );
		grip.addEventListener( "pointerup", up );
		grip.addEventListener( "pointercancel", cancel );
		grip.addEventListener( "keydown", escape );
	};

	document.addEventListener( "pointerdown", e => {
		const grip = e.target.closest( "[data-sort-url] [data-drag]" );
		if ( grip && e.button === 0 ) {
			drag( grip, e );
		}
	} );

	document.addEventListener( "keydown", e => {
		const grip = e.target.closest?.( "[data-sort-url] [data-drag]" );
		if ( !grip || !e.altKey || ( e.key !== "ArrowUp" && e.key !== "ArrowDown" ) ) {
			return;
		}
		e.preventDefault();
		const body = grip.closest( "tbody" );
		const row = grip.closest( "tr" );
		const rows = rowsOf( body );
		const neighbour = rows[ rows.indexOf( row ) + ( e.key === "ArrowUp" ? -1 : 1 ) ];
		if ( !neighbour ) {
			return;
		}
		if ( e.key === "ArrowUp" ) {
			neighbour.before( row );
		}
		else {
			neighbour.after( row );
		}
		save( body, row );
	} );
} )();

// The table card scrolls sideways, which would clip an absolutely placed menu.
document.querySelectorAll( "[data-row-menu]" ).forEach( button => bootstrap.Dropdown.getOrCreateInstance( button, {
	popperConfig: config => ( { ...config, strategy: "fixed" } )
} ) );

// Bootstrap closes an open menu before the row's click handler runs, so a click that only closes a menu is noted first.
let rowMenuWasOpen = false;
document.addEventListener( "click", () => rowMenuWasOpen = !!document.querySelector( ".admin-row-menu-panel.show" ), true );

// A click anywhere on a row with an .admin-row-link opens it, except on its controls or within a finger's width of the grip and row menu.
document.addEventListener( "click", e => {
	const row = e.target.closest( ".admin-table > tbody > tr" );
	const link = row?.querySelector( ".admin-row-link" );
	if ( !link || rowMenuWasOpen || e.button !== 0 || e.target.closest( "a, button, input, select, textarea, label, form, .dropdown-menu" ) || getSelection()?.toString() ) {
		return;
	}
	const controls = [ ...row.querySelectorAll( "[data-drag], [data-row-menu]" ) ].map( control => control.getBoundingClientRect() );
	if ( controls.length > 0 && e.clientX < Math.max( ...controls.map( r => r.right ) ) + 12 && e.clientY < Math.max( ...controls.map( r => r.bottom ) ) + 12 ) {
		return;
	}
	if ( e.ctrlKey || e.metaKey ) {
		window.open( link.href, "_blank" );
		return;
	}
	link.click();
} );

document.addEventListener( "click", event => {
	const button = event.target.closest( "[data-history-preview]" );
	if ( !button ) {
		return;
	}

	const card = button.closest( ".card" );
	const showPreview = button.getAttribute( "aria-pressed" ) !== "true";
	button.setAttribute( "aria-pressed", String( showPreview ) );
	button.classList.toggle( "active", showPreview );
	card.querySelector( "[data-history-source]" ).hidden = showPreview;
	card.querySelector( "[data-history-rendered]" ).hidden = !showPreview;
} );

// A form with data-staff-text (the Preview handler's URL) re-renders its preview on the server as staff type, so it matches the public page.
( () => {
	const form = document.querySelector( "form[data-staff-text]" );
	if ( !form?.dataset.staffText ) {
		return;
	}

	const input = form.querySelector( "[data-staff-text-input]" );
	const preview = form.querySelector( "[data-staff-text-preview]" );
	const problems = form.querySelector( "[data-staff-text-problems]" );
	let timer = 0;
	let sent = 0;

	const refresh = async () => {
		const request = ++sent;
		const result = await fetch( form.dataset.staffText, {
			method: "POST",
			headers: {
				"Content-Type": "application/json",
				RequestVerificationToken: form.querySelector( "input[name=__RequestVerificationToken]" )?.value ?? ""
			},
			body: JSON.stringify( { text: input.value } )
		} ).then( response => response.ok ? response.json() : null, () => null );

		// A slower earlier reply mustn't replace a newer one.
		if ( !result || request !== sent ) {
			return;
		}
		preview.innerHTML = result.html;
		problems.replaceChildren( ...result.problems.map( problem => {
			const item = document.createElement( "li" );
			item.className = problem.blocks ? "admin-text-problem" : "admin-text-reminder";
			item.textContent = problem.message;
			return item;
		} ) );
	};

	input.addEventListener( "input", () => {
		clearTimeout( timer );
		timer = setTimeout( refresh, 400 );
	} );

	form.addEventListener( "click", e => {
		const button = e.target.closest( "[data-insert]" );
		if ( !button ) {
			return;
		}
		input.focus();
		input.setRangeText( `[${button.dataset.insert}](value)`, input.selectionStart, input.selectionEnd, "end" );
		input.dispatchEvent( new Event( "input", { bubbles: true } ) );
	} );

	const filter = form.querySelector( "[data-values-filter]" );
	filter?.addEventListener( "input", () => {
		const words = filter.value.toLowerCase().split( /\s+/ ).filter( Boolean );
		let shown = 0;
		form.querySelectorAll( "[data-values-group]" ).forEach( group => {
			let groupShown = 0;
			group.querySelectorAll( "[data-values-row]" ).forEach( row => {
				const text = `${group.querySelector( "h3" ).textContent} ${row.textContent}`.toLowerCase();
				const match = words.every( word => text.includes( word ) );
				row.hidden = !match;
				groupShown += match ? 1 : 0;
			} );
			group.hidden = groupShown === 0;
			shown += groupShown;
		} );
		form.querySelector( "[data-values-none]" ).hidden = shown > 0;
	} );
	filter?.addEventListener( "keydown", e => {
		if ( e.key === "Enter" ) {
			e.preventDefault();
		}
	} );
} )();

// data-guard="dirty" marks a form re-shown with validation errors: its values aren't saved yet.
( () => {
	const form = document.querySelector( "form[data-guard]" );
	const modalElement = document.getElementById( "leave-modal" );
	if ( !form || !modalElement ) {
		return;
	}

	const modal = bootstrap.Modal.getOrCreateInstance( modalElement );
	const state = () => new URLSearchParams( new FormData( form ) ).toString();
	const initial = state();
	let leaving = false;
	let proceed = null;

	const isDirty = () => !leaving && ( form.dataset.guard === "dirty" || state() !== initial );

	const confirmLeave = action => {
		proceed = action;
		modal.show();
	};

	form.addEventListener( "submit", () => { leaving = true; } );

	// Back only shows the browser's own prompt, so once the form is dirty an extra history entry for this page catches Back and shows this modal instead.
	let trapped = false;
	const trap = () => {
		if ( !trapped && isDirty() ) {
			trapped = true;
			history.pushState( { adminGuard: true }, "" );
		}
	};
	form.addEventListener( "input", trap );
	form.addEventListener( "change", trap );
	trap();

	window.addEventListener( "popstate", () => {
		if ( !trapped ) {
			return;
		}
		trapped = false;
		if ( !isDirty() ) {
			history.back();
			return;
		}
		trap();
		confirmLeave( () => {
			trapped = false;
			history.go( -2 );
		} );
	} );

	document.addEventListener( "click", e => {
		const link = e.target.closest( "a[href]" );
		if ( !link || e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey || link.target === "_blank" ) {
			return;
		}
		const url = new URL( link.href, location.href );
		const samePage = url.origin === location.origin && url.pathname === location.pathname && url.search === location.search;
		if ( ( samePage && url.hash ) || !isDirty() ) {
			return;
		}
		e.preventDefault();
		confirmLeave( () => { location.href = link.href; } );
	} );

	document.addEventListener( "submit", e => {
		if ( e.target === form || !isDirty() ) {
			return;
		}
		e.preventDefault();
		confirmLeave( () => e.target.submit() );
	}, true );

	modalElement.querySelector( "[data-leave]" ).addEventListener( "click", () => {
		leaving = true;
		modal.hide();
		proceed?.();
	} );

	// Reload and closing the tab can only show the browser's own prompt.
	window.addEventListener( "beforeunload", e => {
		if ( isDirty() ) {
			e.preventDefault();
		}
	} );
} )();

// A data-auto-dismiss alert closes after 5 seconds, waiting while the pointer or focus is on it.
document.querySelectorAll( "[data-auto-dismiss]" ).forEach( alert => {
	const close = () => alert.matches( ":hover, :focus-within" ) ? setTimeout( close, 1000 ) : bootstrap.Alert.getOrCreateInstance( alert ).close();
	setTimeout( close, 5000 );
} );

document.querySelectorAll( "[data-bs-toggle='tooltip']" ).forEach( tip => bootstrap.Tooltip.getOrCreateInstance( tip ) );

// A data-switch checkbox enables the fieldset it names; the server keeps a disabled fieldset's stored values.
document.addEventListener( "change", e => {
	const toggle = e.target.closest?.( "input[data-switch]" );
	const fields = toggle && document.getElementById( toggle.dataset.switch );
	if ( fields ) {
		fields.disabled = !toggle.checked;
	}
} );

// Picking an option with data-fill puts its value in the data-fills box when that box is blank.
document.addEventListener( "change", e => {
	const select = e.target.closest?.( "select[data-fills]" );
	const box = select && document.getElementById( select.dataset.fills );
	const fill = select?.selectedOptions[ 0 ]?.dataset.fill;
	if ( box && fill && !box.value ) {
		box.value = fill;
		box.dispatchEvent( new Event( "input", { bubbles: true } ) );
	}
} );

// A [data-image-field] shows its select's picked image (the option's data-thumb) under it, and Remove Image beside it.
document.querySelectorAll( "[data-image-field]" ).forEach( field => {
	const select = field.querySelector( "select" );
	const thumb = field.querySelector( "[data-image-thumb]" );
	const remove = field.querySelector( "[data-image-clear]" );

	const show = () => {
		const src = select.selectedOptions[ 0 ]?.dataset.thumb;
		thumb.src = src ?? "";
		thumb.hidden = !src;
		remove.hidden = !src;
	};

	select.addEventListener( "change", show );
	remove.addEventListener( "click", () => {
		select.value = "";
		select.dispatchEvent( new Event( "change", { bubbles: true } ) );
		field.querySelector( ".admin-picker-toggle" )?.focus();
	} );
	show();
} );

// [data-whats-new] (its handler's URL) re-renders on the server from the editor's form as staff change it.
( () => {
	const frame = document.querySelector( "[data-whats-new]" );
	const form = document.querySelector( "form[data-guard]" );
	if ( !frame?.dataset.whatsNew || !form ) {
		return;
	}

	let timer = 0;
	let sent = 0;

	const refresh = async () => {
		const request = ++sent;
		const html = await fetch( frame.dataset.whatsNew, { method: "POST", body: new FormData( form ) } )
			.then( response => response.ok ? response.text() : null, () => null );

		// A slower earlier reply mustn't replace a newer one.
		if ( html === null || request !== sent ) {
			return;
		}
		frame.innerHTML = html;
	};

	const schedule = () => {
		clearTimeout( timer );
		timer = setTimeout( refresh, 400 );
	};

	form.addEventListener( "input", schedule );
	form.addEventListener( "change", schedule );
} )();

( () => {
	const toggles = [ ...document.querySelectorAll( "[data-bs-toggle='popover']" ) ];
	toggles.forEach( toggle => bootstrap.Popover.getOrCreateInstance( toggle ) );

	const hideOthers = target => toggles.forEach( toggle => {
		const popover = bootstrap.Popover.getInstance( toggle );
		if ( !toggle.contains( target ) && !popover?.tip?.contains( target ) ) {
			popover?.hide();
		}
	} );

	document.addEventListener( "click", e => hideOthers( e.target ) );
	document.addEventListener( "keydown", e => {
		if ( e.key === "Escape" ) {
			hideOthers( null );
		}
	} );
} )();
