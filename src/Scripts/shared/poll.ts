/* One timer for every page that keeps itself current: the court refresh and the member reservation alerts run together. */

const Every = 60_000;

interface Task { run: () => void; hidden: boolean; }

const tasks: Task[] = [];
let last = Date.now();

const run = ( all: boolean ): void => {
	if ( all ) last = Date.now();
	tasks.filter( t => all || t.hidden ).forEach( t => t.run() );
};

/** Runs the task on each tick; a task with hidden set also runs while the tab is in the background. */
export function onPoll( task: () => void, hidden = false ): void {
	tasks.push( { run: task, hidden } );
	if ( tasks.length > 1 ) return;

	setInterval( () => run( !document.hidden ), Every );

	// A tab in the background skips its turns, so it catches up as soon as it's shown.
	document.addEventListener( "visibilitychange", () => {
		if ( !document.hidden && Date.now() - last >= Every ) run( true );
	} );
}
