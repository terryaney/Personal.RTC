export const closest = <T extends Element = HTMLElement>( target: EventTarget | null, selector: string ): T | null =>
	target instanceof Element ? target.closest<T>( selector ) : null;

export const requestToken = ( scope: ParentNode = document ): string =>
	scope.querySelector<HTMLInputElement>( "input[name=__RequestVerificationToken]" )?.value ?? "";

export const postJson = ( url: string, body: unknown, scope: ParentNode = document ): Promise<Response> => fetch( url, {
	method: "POST",
	headers: {
		"Content-Type": "application/json",
		RequestVerificationToken: requestToken( scope )
	},
	body: JSON.stringify( body )
} );
