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

		for ( const option of select.options ) {
			if ( option.value === "" && !optional ) {
				continue;
			}
			const item = document.createElement( "button" );
			item.type = "button";
			item.className = "dropdown-item";
			item.tabIndex = -1;
			item.disabled = option.disabled;
			item.dataset.value = option.value;
			item.setAttribute( "role", "option" );
			item.innerHTML = '<svg class="admin-menu-ico" aria-hidden="true"><use href="#admin-i-check" /></svg>';
			item.append( option.text );
			menu.append( item );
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
		const items = () => [ ...menu.querySelectorAll( "[role=option]:not(:disabled)" ) ];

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
			( menu.querySelector( "[aria-selected=true]:not(:disabled)" ) ?? items()[ 0 ] )?.focus();
		} );

		menu.addEventListener( "keydown", e => {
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

		sync();
	};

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
	if ( !form ) {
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

	// Back, reload and closing the tab can only show the browser's own prompt.
	window.addEventListener( "beforeunload", e => {
		if ( isDirty() ) {
			e.preventDefault();
		}
	} );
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
