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
		pending = form;
		modal.show();
	} );

	ok.addEventListener( "click", () => {
		modal.hide();
		pending?.submit();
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
