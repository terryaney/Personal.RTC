import { requestToken } from "./dom.js";
import { filesOf, clearFiles } from "./file-drop.js";

interface SavedDocument {
	id: number;
	title: string;
	fileName: string;
}

interface Upload {
	url: string;
	replacing: HTMLOptionElement | null;
	updateLabel: string;
	done( document: SavedDocument ): void;
}

let openUpload: ( ( upload: Upload ) => void ) | null = null;

const suggestFileName = ( name: string ) => {
	const stem = name.replace( /\.pdf$/i, "" ).trim().replace( /\s+/g, "_" ).replace( /[^A-Za-z0-9_-]/g, "" );
	return stem ? `${stem}.pdf` : "";
};

const suggestTitle = ( name: string ) => name.replace( /\.pdf$/i, "" ).replace( /[_-]+/g, " " ).trim();

// A [data-document-picker] (Shared/_DocumentPicker) is a document field: the picker, then Update (a new file for the picked
// document, same URL) and Upload New (a new document, then picked), both through the upload dialog.
export function startDocumentPickers(): void {
	const hosts = [ ...document.querySelectorAll<HTMLElement>( "[data-document-picker]" ) ];
	if ( hosts.length === 0 ) return;

	startUploadModal();
	hosts.forEach( host => {
		const select = host.querySelector<HTMLSelectElement>( "[data-document-select]" );
		const update = host.querySelector<HTMLButtonElement>( "[data-document-update]" );
		const add = host.querySelector<HTMLButtonElement>( "[data-document-new]" );
		const status = host.nextElementSibling instanceof HTMLElement && host.nextElementSibling.matches( "[data-document-status]" ) ? host.nextElementSibling : null;
		if ( !select || !update || !add ) return;

		const say = ( text: string ) => {
			if ( !status ) return;
			status.textContent = text;
			status.hidden = text === "";
		};
		select.addEventListener( "change", () => {
			update.disabled = select.value === "";
			say( "" );
		} );

		update.addEventListener( "click", () => {
			const picked = select.selectedOptions[ 0 ];
			if ( !picked || picked.value === "" ) return;

			openUpload?.( {
				url: host.dataset.documentReplace ?? "",
				replacing: picked,
				updateLabel: update.dataset.documentUpdate ?? "Update File",
				done: saved => say( `Updated the file of ${saved.title}. /documents/${saved.fileName} now serves the new PDF.` )
			} );
		} );

		add.addEventListener( "click", () => openUpload?.( {
			url: host.dataset.documentUpload ?? "",
			replacing: null,
			updateLabel: "",
			done: saved => {
				const option = Object.assign( document.createElement( "option" ), { value: String( saved.id ), text: saved.title } );
				option.dataset.note = saved.fileName;
				option.dataset.uses = "[]";
				const after = [ ...select.options ].find( o => o.value !== "" && o.text.localeCompare( saved.title, undefined, { sensitivity: "base" } ) > 0 );
				select.insertBefore( option, after ?? null );
				select.dispatchEvent( new Event( "picker:refresh" ) );
				select.value = option.value;
				select.dispatchEvent( new Event( "change", { bubbles: true } ) );
				say( `Added ${saved.title} at /documents/${saved.fileName}.` );
			}
		} ) );
	} );
}

function startUploadModal(): void {
	const element = document.querySelector<HTMLElement>( "[data-document-modal]" );
	const title = element?.querySelector<HTMLElement>( "[data-document-modal-title]" );
	const replaceText = element?.querySelector<HTMLElement>( "[data-document-replace-text]" );
	const name = element?.querySelector<HTMLElement>( "[data-document-name]" );
	const url = element?.querySelector<HTMLElement>( "[data-document-url]" );
	const others = element?.querySelector<HTMLElement>( "[data-document-others]" );
	const drop = element?.querySelector<HTMLElement>( "[data-filedrop]" );
	const dropTitle = drop?.querySelector<HTMLElement>( ".admin-filedrop-title" );
	const error = drop?.querySelector<HTMLElement>( "[data-filedrop-error]" );
	const fields = element?.querySelector<HTMLElement>( "[data-document-new-fields]" );
	const docTitle = element?.querySelector<HTMLInputElement>( "[data-document-title]" );
	const fileName = element?.querySelector<HTMLInputElement>( "[data-document-file-name]" );
	const ok = element?.querySelector<HTMLButtonElement>( "[data-document-ok]" );
	if ( !element || !title || !replaceText || !name || !url || !others || !drop || !dropTitle || !error || !fields || !docTitle || !fileName || !ok ) return;

	const modal = bootstrap.Modal.getOrCreateInstance( element );
	let upload: Upload | null = null;
	let label = "";
	let suggested = "";
	let suggestedTitle = "";
	let busy = false;

	const ready = () => {
		ok.disabled = busy || filesOf( drop ).length === 0;
	};
	drop.addEventListener( "filedrop:change", () => {
		const file = filesOf( drop )[ 0 ];
		if ( file && !upload?.replacing ) {
			if ( fileName.value === suggested ) {
				fileName.value = suggested = suggestFileName( file.name );
			}
			if ( docTitle.value === suggestedTitle ) {
				docTitle.value = suggestedTitle = suggestTitle( file.name );
			}
		}
		ready();
	} );

	// A dialog closed mid-upload can't be stopped, so Cancel and the X wait for the answer.
	element.addEventListener( "hide.bs.modal", e => {
		if ( busy ) e.preventDefault();
	} );

	openUpload = next => {
		upload = next;
		const replacing = next.replacing;
		label = replacing ? "Update File" : "Upload and Pick";
		title.textContent = replacing ? next.updateLabel : "Upload New Document";
		dropTitle.textContent = replacing ? "Upload Updated PDF" : "Add the PDF";
		replaceText.hidden = !replacing;
		fields.hidden = !!replacing;

		if ( replacing ) {
			name.textContent = replacing.text;
			url.textContent = `/documents/${replacing.dataset.note ?? ""}`;
			const uses = JSON.parse( replacing.dataset.uses ?? "[]" ) as string[];
			others.hidden = uses.length === 0;
			others.textContent = `Also used by ${uses.join( ", " )}; they'll show the new file too.`;
		}

		clearFiles( drop );
		docTitle.value = fileName.value = suggested = suggestedTitle = "";
		ok.textContent = label;
		ready();
		modal.show();
	};

	ok.addEventListener( "click", async () => {
		const file = filesOf( drop )[ 0 ];
		if ( !upload || !file ) return;

		busy = true;
		ready();
		ok.innerHTML = '<span class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>Uploading…';

		const body = new FormData();
		body.append( "file", file );
		if ( upload.replacing ) {
			body.append( "id", upload.replacing.value );
		}
		else {
			body.append( "title", docTitle.value );
			body.append( "fileName", fileName.value );
		}

		const response = await fetch( upload.url, {
			method: "POST",
			headers: { RequestVerificationToken: requestToken() },
			body
		} ).catch( () => null );

		busy = false;
		ok.textContent = label;

		if ( response?.ok ) {
			const saved = await response.json() as SavedDocument;
			modal.hide();
			upload.done( saved );
			return;
		}

		const message = response ? ( await response.json().catch( () => null ) as { message?: string } | null )?.message : null;
		error.hidden = false;
		error.textContent = message ?? `${file.name} couldn't be uploaded. Please try again.`;
		ready();
	} );
}

// A document's page or Add Document (form[data-document-form]): the drop box's PDF posts with the form, and when adding,
// it fills Title and File Name, which Save confirms since the URL can't change later.
export function startDocumentForms(): void {
	document.querySelectorAll<HTMLFormElement>( "form[data-document-form]" ).forEach( form => {
		const drop = form.querySelector<HTMLElement>( "[data-filedrop]" );
		const input = form.querySelector<HTMLInputElement>( "[data-document-file]" );
		const docTitle = form.querySelector<HTMLInputElement>( "[data-document-title]" );
		const fileName = form.querySelector<HTMLInputElement>( "[data-document-file-name]" );
		if ( !drop || !input ) return;

		let suggested = fileName?.value ?? "";
		let suggestedTitle = docTitle?.value ?? "";

		const confirm = () => {
			const value = fileName?.value.trim();
			if ( value ) {
				form.dataset.confirm = `This document's public URL will be /documents/${value}. It won't change later.`;
				form.dataset.confirmTitle = "Save This Document's URL?";
				form.dataset.confirmButton = "Save";
			}
			else {
				delete form.dataset.confirm;
			}
		};

		drop.addEventListener( "filedrop:change", () => {
			const files = filesOf( drop );
			const transfer = new DataTransfer();
			files.forEach( file => transfer.items.add( file ) );
			input.files = transfer.files;
			// The unsaved-changes guard compares the form's fields, and an empty file input looks the same as a chosen one.
			if ( files.length > 0 ) {
				input.name = input.dataset.name ?? "";
			}
			else {
				input.removeAttribute( "name" );
			}

			const file = files[ 0 ];
			if ( file && fileName && fileName.value === suggested ) {
				fileName.value = suggested = suggestFileName( file.name );
				confirm();
			}
			if ( file && docTitle && docTitle.value === suggestedTitle ) {
				docTitle.value = suggestedTitle = suggestTitle( file.name );
			}
			input.dispatchEvent( new Event( "change", { bubbles: true } ) );
		} );

		fileName?.addEventListener( "input", confirm );
		confirm();
	} );
}
