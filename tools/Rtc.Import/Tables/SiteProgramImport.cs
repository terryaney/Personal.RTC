using System.Globalization;
using System.Text.RegularExpressions;
using Rtc.Import.Report;
using Rtc.Import.Source;

namespace Rtc.Import.Tables;

public static partial class SiteProgramImport
{
	/// <param name="Variant">A schedule of the program with the same slug (JD Evening, JD Saturday), folded into it.</param>
	private sealed record Approved( string Slug, ProgramGroup Group, string? Variant = null, bool RecordDropInNames = false, string? ShortName = null );

	private static readonly Dictionary<string, Approved> programs = new()
	{
		[ "Junior.Quickstart" ] = new( "quickstart", ProgramGroup.Junior, ShortName: "QS" ),
		[ "Junior.JD.Evening" ] = new( "junior-development", ProgramGroup.Junior, "Evening" ),
		[ "Junior.JD" ] = new( "junior-development", ProgramGroup.Junior, ShortName: "JD" ),
		[ "Junior.JD.Saturday" ] = new( "junior-development", ProgramGroup.Junior, "Saturday" ),
		[ "Junior.APD" ] = new( "advanced-player-development", ProgramGroup.Junior, ShortName: "APD" ),
		[ "Adult.InstructionalLeague" ] = new( "instructional-leagues", ProgramGroup.Adult, RecordDropInNames: true, ShortName: "Leagues" ),
		[ "Adult.GroupLessons" ] = new( "group-lessons", ProgramGroup.Adult ),
		[ "Adult.DrillPlay" ] = new( "drill-and-play", ProgramGroup.Adult ),
		[ "Adult.LiveBall" ] = new( "live-ball-games", ProgramGroup.Adult, RecordDropInNames: true ),
		[ "Adult.Cardio" ] = new( "cardio-tennis", ProgramGroup.Adult, RecordDropInNames: true ),
		[ "Adult.BootCamp" ] = new( "boot-camp", ProgramGroup.Adult, RecordDropInNames: true ),
		[ "Adult.TGIThursday" ] = new( "tgi-thursday", ProgramGroup.Adult, RecordDropInNames: true ),
		[ "Senior.Doubles" ] = new( "senior-doubles", ProgramGroup.Senior, RecordDropInNames: true )
	};

	/// <summary>Timetable column header → the level name it stands for.</summary>
	private static readonly Dictionary<string, string> levelAliases = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Quick Start I" ] = "Quickstart I",
		[ "Quick Start II" ] = "Quickstart II",
		[ "Beginner" ] = "Beginners",
		[ "Adv Beginner" ] = "Advanced Beginner",
		[ "Tourney Group" ] = "Tournament Group",
		[ "Big Dogs" ] = "Big Dog"
	};

	/// <param name="From">The source text the price comes from.</param>
	/// <param name="Note">A Take Note line for what the price fields can't say.</param>
	private sealed record ApprovedPrice( int Cents, string Unit, string From, int? PublicCents = null, string? Note = null );

	/// <summary>Keyed by source ID and site code; list prices the club confirmed (2026-11-16) where no cost shape gives one.</summary>
	private static readonly Dictionary<(string Id, string Site), ApprovedPrice> approvedPrices = new()
	{
		[ ( "Junior.APD", "indoor" ) ] = new( 19800, "9 Week Session", "$198 per 9-week session (attend once per week); $376 (attend twice per week)" ),
		[ ( "Junior.APD", "outdoor" ) ] = new( 27500, "15 Classes", "Cost is $275.00 for 15 classes. You must pay for the first <b>15</b> times at beginning of summer. (NO REFUNDS)" ),
		[ ( "Senior.Doubles", "indoor" ) ] = new( 900, "Visit", "$9.00 +tax/member; $19.00 +tax/public ", PublicCents: 1900, Note: "Prices are plus tax." )
	};

	/// <summary>Keyed by source ID, site code and session name; sessions Terry supplied (2026-11-16), accepted 2026-11-18 and listed in RTC-09.</summary>
	private static readonly Dictionary<(string Id, string Site, string Session), (ProgramSession Session, string Reason)> sessionPlaceholders = new()
	{
		[ ( "Senior.Doubles", "indoor", "Starts Monday" ) ] = (
			new ProgramSession { Name = "All Season", Ranges = [ new DateRange { First = new( 2026, 9, 14 ), Last = new( 2027, 5, 29 ) } ] },
			"start from Terry, end from the other indoor programs' last session" )
	};

	/// <summary>Keyed by source ID, site code and column header.</summary>
	private static readonly Dictionary<(string Id, string Site, string Column), string> droppedColumns = new()
	{
		[ ( "Junior.APD", "outdoor", "Elite Big Dog" ) ] = "the club dropped the Elite Big Dog program (2026-11-16)"
	};

	/// <summary>Keyed by source ID, site code and the note as typed.</summary>
	private static readonly Dictionary<(string Id, string Site, string Note), string> droppedNotes = new()
	{
		[ ( "Junior.JD", "outdoor", "No Classes Thursday  July 4th, 2023" ) ] =
			"July 4, 2026 is a Saturday, JD runs Monday-Thursday and its sessions already skip that week (club asked for this year's date, 2026-11-16)"
	};

	/// <param name="AddsNote">A Take Note line for what Membership can't say (Terry, 2026-11-22, replacing MembershipNote).</param>
	/// <param name="KeepInNotes">The part of the note that stays in Notes.</param>
	/// <param name="RepeatsDue">The source text that repeats a `MembershipDue` row, with that row's Indoor label.</param>
	private sealed record MembershipMove( ProgramMembership Membership, string? AddsNote = null, string? KeepInNotes = null, (string Text, string DueLabel, int Cents)? RepeatsDue = null );

	private static readonly Dictionary<string, MembershipMove> membershipNotes = new()
	{
		[ "Membership NOT required for Beginner through Advanced levels." ] = new( ProgramMembership.NotRequired ),
		[ "Junior membership required for all APD levels which include Tournament group, Excellence, and Big Dog ($26/month plus tax)." ] =
			new( ProgramMembership.Required, AddsNote: "Junior membership required.", RepeatsDue: ( "($26/month plus tax)", "Junior", 2600 ) ),
		[ "Membership required. Meet at Indoor site on rainy days." ] = new( ProgramMembership.Required, KeepInNotes: "Meet at Indoor site on rainy days." )
	};

	private static readonly Dictionary<string, (string Text, string Dropped, string Reason)> registrationSplits = new()
	{
		[ "Prior to date of attendance.  Adult classes start Monday, June 1st" ] = ( "Prior to date of attendance.", "Adult classes start Monday, June 1st", "Terry, 2026-11-16" )
	};

	/// <summary>Keyed by source ID, site code and the first line of the row label: rows that become a special day with this label; their other label lines are in the approved Take Note line (Terry, 2026-11-25, replacing the dropped row).</summary>
	private static readonly Dictionary<(string Id, string Site, string Label), string> specialRows = new()
	{
		[ ( "Junior.APD", "indoor", "Saturday Afternoon Live" ) ] = "Saturday Afternoon Live"
	};

	/// <summary>Special days that only a note describes, added to every schedule of the program (Terry, 2026-11-25).</summary>
	private static readonly Dictionary<(string Id, string Site), (string Label, DayOfWeek Day, string LevelKey, TimeOnly Start, TimeOnly End)> addedSpecialRows = new()
	{
		[ ( "Junior.JD", "indoor" ) ] = ( "Advanced Saturday Match Play", DayOfWeek.Saturday, "advanced", new TimeOnly( 14, 0 ), new TimeOnly( 15, 30 ) )
	};

	/// <summary>Keyed by source ID, site code and the note as typed: Take Note lines reworded by Terry (markdown), since a special day row now gives the times (2026-11-25).</summary>
	private static readonly Dictionary<(string Id, string Site, string Note), string> rewrittenNotes = new()
	{
		[ ( "Junior.APD", "indoor", "Saturday Afternoon Live: Call week to week to register. Match play 2:00-3:30pm, $16/time (members), $26/time (public). PUNCH CARDS available for Members... purchase 5 times get ONE FREE! Begins October 3." ) ] =
			"[Saturday Afternoon Live](bold): match play that begins [October 3](bold). Call week to week to register. Per time, [$16 for members](bold) and [$26 for the public](bold). Punch cards for members: [buy 5 times, get one free!](bold)",
		[ ( "Junior.JD", "indoor", "Advanced Satruday Match Play - Saturdays (2:00-3:30pm), $16 Member/$26 Non-Member - Begins October 3" ) ] =
			"[Advanced Saturday Match Play](bold): begins [October 3](bold). Per time, [$16 for members](bold) and [$26 for the public](bold)."
	};

	private sealed record SourceColumn( string Label, string? LevelKey );

	/// <param name="Special">A special day's label; null for a weekly row.</param>
	private sealed record SourceRow( string Label, DayOfWeek[] Days, List<List<TimeRange>> Cells, string? Special = null );

	private sealed record SourceTable( string Title, List<SourceColumn> Columns, List<SourceRow> Rows );

	public static void Import( RtcSettings source, SeededSites sites, RtcDbContext db, ImportReport report )
	{
		var table = report.Table(
			"SiteProgram",
			sourceRows: source.Programs.Sum( p => ( p.Indoor is null ? 0 : 1 ) + ( p.Outdoor is null ? 0 : 1 ) ),
			"Site", "Group", "Sort", "Slug", "Name", "Short Name", "Lede", "Price", "Membership", "Levels", "Schedules", "Notes" );

		var context = new Context( source, table );

		foreach ( var missing in programs.Keys.Where( k => !source.Programs.Any( p => p.ID == k ) ) )
		{
			table.NotParsed( "Programs", missing, "Has an approved slug but no source program" );
		}

		var levels = new Dictionary<string, (List<ProgramLevel> Levels, string? Lede)>();
		foreach ( var program in source.Programs )
		{
			if ( !programs.ContainsKey( program.ID ) )
			{
				table.NotParsed( $"Program \"{program.ID}\"", program.ID, "No approved slug; not imported" );
				continue;
			}
			levels.Add( program.ID, Levels( program, context ) );
		}

		foreach ( var ( site, name ) in new[] { ( sites.Indoor, "Indoor" ), ( sites.Outdoor, "Outdoor" ) } )
		{
			var rows = new Dictionary<string, SiteProgram>();
			var variants = new List<(Approved Approved, SiteProgram Row, string Where)>();

			foreach ( var program in source.Programs.Where( p => levels.ContainsKey( p.ID ) ) )
			{
				var block = site == sites.Indoor ? program.Indoor : program.Outdoor;
				if ( block is null )
				{
					continue;
				}

				var approved = programs[ program.ID ];
				var where = $"{program.ID} {name}";
				var ( programLevels, lede ) = levels[ program.ID ];
				var notes = new List<string>();

				var row = new SiteProgram
				{
					Site = site,
					Group = approved.Group,
					Slug = approved.Slug,
					Name = program.Name,
					ShortName = approved.ShortName,
					Lede = lede,
					Active = true
				};

				SetCost( row, program.ID, site.Code, block, where, notes, context );
				SetDropInNames( row, approved, where, context );
				SetMembershipAndNotes( row, program.ID, site.Code, block, where, notes, context );
				SetRegistration( row, block, where, notes, context );
				row.Notes = notes.Count == 0 ? null : string.Join( "\n", notes );

				var sessions = Sessions( program.ID, site.Code, block, where, context );
				var tables = Timetables( program.ID, site.Code, block, programLevels, where, context );
				row.Levels = LevelsFor( row.Name, programLevels, tables, where, context );
				row.Schedules = SchedulesFor( tables, sessions, row.Levels, where, context );

				if ( addedSpecialRows.TryGetValue( ( program.ID, site.Code ), out var added ) )
				{
					context.Use( $"added row {program.ID} {site.Code}" );
					var special = new HoursRow { Label = added.Label, Days = [ added.Day ], Cells = [ new HoursCell { LevelKey = added.LevelKey, Times = [ new TimeRange { Start = added.Start, End = added.End } ] } ] };
					row.Schedules = [ .. row.Schedules.Select( s => s with { Hours = [ .. HoursRow.InOrder( [ .. s.Hours, special ] ) ] } ) ];
					context.Table.Moved( $"{where} Weekly Hours", added.Label, $"Special day added from the note: {added.Day} {Time( added.Start )}-{Time( added.End )}, {added.LevelKey}" );
				}

				if ( approved.Variant is null )
				{
					rows.Add( approved.Slug, row );
				}
				else
				{
					variants.Add( ( approved, row, where ) );
				}
			}

			foreach ( var ( approved, variant, where ) in variants )
			{
				FoldVariant( rows[ approved.Slug ], variant, approved.Variant!, where, context );
			}

			foreach ( var group in rows.Values.GroupBy( r => r.Group ) )
			{
				var sort = 0;
				foreach ( var row in group )
				{
					row.Sort = ++sort;
					if ( site.Code == "indoor" && row.Slug == "junior-development" )
						row.Levels = [ .. row.Levels.Select( l => l.Key == "beginners" && l.MediumName == "Beginner" ? l with { MediumName = null } : l ) ];
					row.Rekey();
					db.SitePrograms.Add( row );
					table.Row(
						name, row.Group, row.Sort, row.Slug, row.Name, row.ShortName, row.Lede,
						$"{Money( row.PriceCents )}{( row.PublicPriceCents is { } pub ? $" / {Money( pub )} public" : "" )}{( row.PriceUnit is null ? "" : $" per {row.PriceUnit}" )}",
						row.Membership.ToString(),
						string.Join( ", ", row.Levels.Select( l => l.MediumName is null ? l.Name : $"{l.Name} ({l.MediumName})" ) ),
						string.Join( "\n\n", row.Schedules.Select( Describe ) ),
						row.Notes );
				}
			}
		}

		foreach ( var unused in context.UnusedApprovals() )
		{
			table.NotParsed( "Programs", unused, "Approved in the step but matches no source value" );
		}
	}

	private static (List<ProgramLevel> Levels, string? Lede) Levels( SourceProgram program, Context context )
	{
		var levels = new List<ProgramLevel>();
		var lede = new List<string>();

		foreach ( var cell in program.Description )
		{
			var where = $"{program.ID} Description";
			var match = LevelPattern().Match( cell );
			if ( !match.Success )
			{
				lede.Add( context.Markdown( cell, where ) );
				continue;
			}

			var name = Parse.PlainText( match.Groups[ "name" ].Value );
			var key = Slug( name );
			if ( levels.Any( l => l.Key == key ) )
			{
				context.Table.NotParsed( where, cell, $"A second level with key \"{key}\"; level left out" );
				continue;
			}

			levels.Add( new ProgramLevel { Key = key, Name = name, Description = context.Markdown( match.Groups[ "text" ].Value, where ) } );
		}

		return ( levels, lede.Count == 0 ? null : string.Join( "\n\n", lede ) );
	}

	private static List<ProgramLevel> LevelsFor( string programName, List<ProgramLevel> levels, List<SourceTable> tables, string where, Context context )
	{
		var columns = tables.SelectMany( t => t.Columns ).ToList();

		if ( levels.Count > 0 )
		{
			return [ .. levels.Select( l => columns.FirstOrDefault( c => c.LevelKey == l.Key ) is { } column && column.Label != l.Name ? l with { MediumName = column.Label } : l ) ];
		}

		var made = new List<ProgramLevel>();
		foreach ( var column in columns.Where( c => !made.Any( l => l.Key == c.LevelKey ) ) )
		{
			made.Add( new ProgramLevel { Key = column.LevelKey!, Name = column.Label == TimeHeading ? programName : column.Label } );
		}

		if ( made.Count > 1 && made.All( l => Rating( l.Name ) is not null ) )
		{
			made = [ .. made.OrderBy( l => Rating( l.Name ) ) ];
		}

		if ( made.Count == 0 )
		{
			made.Add( new ProgramLevel { Key = Slug( programName ), Name = programName } );
		}

		context.Table.Moved( $"{where} Levels", string.Join( " | ", columns.Select( c => c.Label ).Distinct() ), $"No levels in the source; made from the timetable headings: {string.Join( ", ", made.Select( l => l.Name ) )}" );
		return made;
	}

	private static List<ProgramSchedule> SchedulesFor( List<SourceTable> tables, List<ProgramSession> sessions, List<ProgramLevel> levels, string where, Context context )
	{
		if ( tables.Count == 0 )
		{
			return [ new ProgramSchedule { Name = DefaultSchedule, Sessions = sessions } ];
		}

		return
		[
			.. tables.Select( t =>
			{
				var takeNote = new List<string>();
				var hours = new List<HoursRow>();

				foreach ( var row in t.Rows )
				{
					if ( row.Special is null && RowExtraPattern().Match( row.Label ) is { Success: true } extra && !DaytimeEveningPattern().IsMatch( extra.Groups[ "extra" ].Value ) )
					{
						var line = $"- {HoursRow.NameOf( row.Days )} is {extra.Groups[ "extra" ].Value.ToLowerInvariant()}.";
						takeNote.Add( line );
						context.Table.Moved( $"{where} \"{t.Title}\" row", row.Label, $"Take Note: \"{line}\"" );
					}

					var cells = t.Columns
						.Select( ( c, i ) => ( c.LevelKey, Times: row.Cells[ i ] ) )
						.Where( c => c.LevelKey is not null && levels.Any( l => l.Key == c.LevelKey ) && c.Times.Count > 0 )
						.Select( c => new HoursCell { LevelKey = c.LevelKey!, Times = c.Times } )
						.ToList();
					hours.Add( new HoursRow { Label = row.Special, Days = [ .. row.Days ], Cells = cells } );
				}

				return new ProgramSchedule
				{
					Name = tables.Count == 1 ? DefaultSchedule : DaytimePattern().IsMatch( t.Title ) ? "Daytime" : EveningPattern().IsMatch( t.Title ) ? "Evening" : t.Title,
					TakeNote = takeNote.Count == 0 ? null : string.Join( "\n", takeNote ),
					Sessions = [ .. sessions ],
					Hours = [ .. HoursRow.InOrder( hours ) ]
				};
			} )
		];
	}

	/// <summary>A variant row (JD Evening) becomes one of its program's schedules; its note lines the program doesn't have go to that schedule's Take Note (Terry, 2026-11-21).</summary>
	private static void FoldVariant( SiteProgram main, SiteProgram variant, string name, string where, Context context )
	{
		if ( main.Schedules is [ { Name: DefaultSchedule } only ] )
		{
			main.Schedules[ 0 ] = only with { Name = "Daytime" };
		}

		var shared = ( main.Notes ?? "" ).Split( '\n' ).ToHashSet();
		var own = ( variant.Notes ?? "" ).Split( '\n' ).Where( l => l.Length > 0 && !shared.Contains( l ) ).ToList();

		foreach ( var schedule in variant.Schedules )
		{
			var takeNote = new[] { schedule.TakeNote }.Concat( own ).Where( l => !string.IsNullOrEmpty( l ) ).ToList();
			main.Schedules.Add( schedule with
			{
				Name = variant.Schedules.Count == 1 ? name : $"{name} {schedule.Name}",
				TakeNote = takeNote.Count == 0 ? null : string.Join( "\n", takeNote )
			} );
		}

		context.Table.Moved( where, variant.Name, $"Folded into {main.Name} as its {name} schedule{( own.Count == 0 ? "" : $", with Take Note: {string.Join( " ", own )}" )}" );
	}

	private static void SetCost( SiteProgram row, string id, string siteCode, ProgramBlock block, string where, List<string> notes, Context context )
	{
		var cost = block.Cost is null ? null : Parse.PlainText( block.Cost );

		if ( approvedPrices.TryGetValue( ( id, siteCode ), out var approved ) )
		{
			context.Use( $"price {id} {siteCode}" );
			row.PriceCents = approved.Cents;
			row.PublicPriceCents = approved.PublicCents;
			row.PriceUnit = approved.Unit;
			if ( approved.Note is not null )
			{
				notes.Add( $"- {approved.Note}" );
			}
			context.Table.Moved( $"{where} {( block.Cost is null ? "Notes" : "Cost" )}", approved.From,
				$"PriceCents = {approved.Cents}{( approved.PublicCents is { } pub ? $", PublicPriceCents = {pub}" : "" )}, PriceUnit = \"{approved.Unit}\"{( approved.Note is null ? "" : $", Take Note \"{approved.Note}\"" )} (club, 2026-11-16)" );
			return;
		}

		if ( cost is null )
		{
			return;
		}

		var match = new[] { CostOnePricePattern(), CostSlashPattern(), CostWordsPattern(), CostMembersFreePattern() }
			.Select( p => p.Match( cost ) )
			.FirstOrDefault( m => m.Success );

		if ( match is null )
		{
			context.Table.NotParsed( $"{where} Cost", block.Cost!, "Not a known cost shape; prices left empty" );
			return;
		}

		row.PriceCents = match.Groups[ "member" ].Success ? Parse.Cents( match.Groups[ "member" ].Value ) : 0;
		row.PublicPriceCents = match.Groups[ "public" ].Success ? Parse.Cents( match.Groups[ "public" ].Value ) : null;
		var unit = match.Groups[ "unit" ].Value.Trim();
		row.PriceUnit = string.Equals( unit, "time", StringComparison.OrdinalIgnoreCase ) ? "Visit" : unit;
	}

	private static void SetDropInNames( SiteProgram row, Approved approved, string where, Context context )
	{
		if ( !approved.RecordDropInNames )
		{
			return;
		}

		where = $"{where} Cost";
		var price = $"{Money( row.PriceCents )}{( row.PriceUnit is null ? "" : $" per {row.PriceUnit}" )}";
		if ( row.PriceUnit != "Visit" || row.PriceCents is null )
		{
			context.Table.NotParsed( where, price, "Approved to record drop in names but has no per-visit price; left off" );
			return;
		}

		row.RecordDropInNames = true;
		context.Table.Moved( where, price, "RecordDropInNames = true, Hidden = false (Terry, 2026-12-02 and 2026-12-03)" );
	}

	/// <summary>A program has no registration fields (Terry, 2026-11-22): a date must match the site's Registration Opens, and a note becomes a Take Note line.</summary>
	private static void SetRegistration( SiteProgram row, ProgramBlock block, string where, List<string> notes, Context context )
	{
		var value = block.RegistrationDate;
		if ( string.IsNullOrWhiteSpace( value ) )
		{
			return;
		}

		where = $"{where} RegistrationDate";
		if ( registrationSplits.TryGetValue( value, out var split ) )
		{
			context.Use( $"registration {value}" );
			context.Table.Moved( where, split.Dropped, $"Not imported: {split.Reason}" );
			value = split.Text;
		}
		else if ( Parse.DayRange( value, context.Source.CurrentYear ) is { } day && day.First == day.Last )
		{
			if ( day.First == row.Site.RegistrationOpens )
			{
				context.Table.Moved( where, value, "Not imported: the program uses its site's Registration Opens, the same date" );
			}
			else
			{
				context.Table.NotParsed( where, value, $"Not imported: differs from the site's Registration Opens ({( row.Site.RegistrationOpens is { } opens ? Format( opens ) : "none" )}); programs use the site's date" );
			}
			return;
		}
		else if ( Parse.Dates( value, context.Source.CurrentYear ) is not [] )
		{
			context.Table.NotParsed( where, value, "Text with a date in it; not imported" );
			return;
		}

		var line = $"Registration: {Parse.PlainText( value ).TrimEnd( '.' )}.";
		notes.Add( $"- {line}" );
		context.Table.Moved( where, value, $"Take Note \"{line}\"" );
	}

	private static void SetMembershipAndNotes( SiteProgram row, string id, string siteCode, ProgramBlock block, string where, List<string> notes, Context context )
	{
		where = $"{where} Notes";

		foreach ( var note in block.Notes )
		{
			if ( droppedNotes.TryGetValue( ( id, siteCode, note ), out var dropReason ) )
			{
				context.Use( $"note {id} {siteCode} {note}" );
				context.Table.Moved( where, note, $"Not imported: {dropReason}" );
				continue;
			}

			if ( rewrittenNotes.TryGetValue( ( id, siteCode, note ), out var rewritten ) )
			{
				context.Use( $"rewritten {id} {siteCode} {note}" );
				notes.Add( $"- {rewritten}" );
				context.Table.Moved( where, note, $"Take Note reworded by Terry: \"{rewritten}\"" );
				continue;
			}

			var text = note;
			if ( membershipNotes.TryGetValue( note, out var move ) )
			{
				context.Use( $"membership {note}" );
				row.Membership = move.Membership;
				if ( move.AddsNote is not null )
				{
					notes.Add( $"- {move.AddsNote}" );
				}
				context.Table.Moved( where, note, $"Membership = {move.Membership}{( move.AddsNote is null ? "" : $", Take Note \"{move.AddsNote}\"" )}" );

				if ( move.RepeatsDue is { } due )
				{
					var source = context.Source.Indoor.MembershipDues.FirstOrDefault( d => d.Key == due.DueLabel );
					if ( source is null || Parse.Cents( source.Value ) != due.Cents )
					{
						context.Table.NotParsed( where, due.Text, $"Differs from MembershipDue Indoor \"{due.DueLabel}\" ({source?.Value ?? "missing"})" );
					}
					else
					{
						context.Table.Moved( where, due.Text, $"Not imported: repeats MembershipDue Indoor \"{due.DueLabel}\"" );
					}
				}

				if ( move.KeepInNotes is null )
				{
					continue;
				}
				text = move.KeepInNotes;
			}

			var dates = Parse.Dates( text, context.Source.CurrentYear );
			if ( dates is null )
			{
				context.Table.NotParsed( where, text, "A date that doesn't exist or doesn't fall on its weekday; kept in Notes" );
			}
			else if ( dates.Any( d => !d.YearGuessed && d.Date.Year < context.Source.CurrentYear ) )
			{
				context.Table.NotParsed( where, text, "A date in a past year; kept in Notes" );
			}

			notes.Add( $"- {context.Markdown( text, where )}" );
		}
	}

	private static List<ProgramSession> Sessions( string id, string siteCode, ProgramBlock block, string where, Context context )
	{
		var sessions = new List<ProgramSession>();

		foreach ( var session in block.Sessions )
		{
			var name = session.Key.Trim();
			var sessionWhere = $"{where} Sessions \"{name}\"";

			if ( sessionPlaceholders.TryGetValue( ( id, siteCode, name ), out var placeholder ) )
			{
				context.Use( $"session {id} {siteCode} {name}" );
				sessions.Add( placeholder.Session );
				context.Table.Moved( sessionWhere, string.Join( "\n", session.Values ), $"Stored as {Describe( placeholder.Session )}: {placeholder.Reason} (Terry, 2026-11-18; listed in RTC-09 for the club to confirm)" );
				continue;
			}

			var ranges = new List<DateRange>();
			var others = new List<string>();
			var failed = false;

			foreach ( var value in session.Values.Select( v => v.Trim() ) )
			{
				if ( RangePattern().Match( value ) is not { Success: true } range )
				{
					others.Add( value );
				}
				else if ( SlashRange( range ) is { } parsed )
				{
					ranges.Add( parsed );
				}
				else
				{
					context.Table.NotParsed( sessionWhere, value, "A range that ends before it starts or has a date that doesn't exist; session not imported" );
					failed = true;
				}
			}

			if ( failed )
			{
				continue;
			}

			if ( ranges.Count == 0 )
			{
				context.Table.NotParsed( sessionWhere, string.Join( "\n", session.Values ), "No date range; session not imported" );
				continue;
			}

			var skips = new List<DateRange>();
			var notes = new List<string>();

			foreach ( var value in others )
			{
				if ( TrySkip( value, ranges, out var skip ) )
				{
					if ( skip is null )
					{
						context.Table.NotParsed( sessionWhere, value, "A skip outside the session's ranges, or a date that doesn't exist; session not imported" );
						failed = true;
					}
					else
					{
						skips.Add( skip );
					}
				}
				else if ( SlashDateAnywherePattern().IsMatch( value ) || Parse.Dates( value, ranges[ 0 ].First.Year ) is not [] )
				{
					context.Table.NotParsed( sessionWhere, value, "A date that isn't a range or a skip; session not imported" );
					failed = true;
				}
				else
				{
					notes.Add( context.Markdown( value, sessionWhere ) );
				}
			}

			if ( !failed )
			{
				sessions.Add( new ProgramSession { Name = name, Ranges = ranges, Skips = skips, Notes = notes.Count == 0 ? null : string.Join( "\n", notes ) } );
			}
		}

		return sessions;
	}

	/// <returns>False when the value isn't a skip; <paramref name="skip"/> is null when it is one that doesn't parse or falls outside the session.</returns>
	private static bool TrySkip( string value, List<DateRange> ranges, out DateRange? skip )
	{
		skip = null;
		DateRange? range;
		if ( SkipDayPattern().Match( value ) is { Success: true } day )
		{
			var text = day.Groups[ "date" ].Value;
			var date = Parse.SlashDate( text ) ?? WithSessionYear( text, ranges );
			range = date is null ? null : new DateRange { First = date.Value, Last = date.Value };
		}
		else if ( NoLeaguesPattern().Match( value ) is { Success: true } noLeagues )
		{
			range = SlashRange( noLeagues );
		}
		else
		{
			return false;
		}

		if ( range is not null && ranges.Any( r => r.First <= range.First && range.Last <= r.Last ) )
		{
			skip = range;
		}
		return true;
	}

	/// <summary>A date with no year takes the year that puts it inside the session (pattern 7's rule for dates inside a dated row).</summary>
	private static DateOnly? WithSessionYear( string text, List<DateRange> ranges )
	{
		foreach ( var year in ranges.SelectMany( r => new[] { r.First.Year, r.Last.Year } ).Distinct() )
		{
			if ( Parse.DayRange( text, year ) is { YearGuessed: true } day && day.First == day.Last && ranges.Any( r => r.First <= day.First && day.First <= r.Last ) )
			{
				return day.First;
			}
		}
		return null;
	}

	private static DateRange? SlashRange( Match match )
	{
		var first = Parse.SlashDate( match.Groups[ "first" ].Value );
		var last = Parse.SlashDate( match.Groups[ "last" ].Value );
		return first is null || last is null || last < first ? null : new DateRange { First = first.Value, Last = last.Value };
	}

	/// <summary>The source's timetables, each column linked to a level's key; a column of a program without levels gets the key its heading will make.</summary>
	private static List<SourceTable> Timetables( string id, string siteCode, ProgramBlock block, List<ProgramLevel> levels, string where, Context context )
	{
		var timetables = new List<SourceTable>();

		foreach ( var schedule in block.Schedules )
		{
			if ( schedule.Rows is not [ var header, .. ] || header.Length < 2 )
			{
				context.Table.NotParsed( $"{where} Schedules \"{schedule.ID}\"", schedule.ID, "No header row with columns; timetable not imported" );
				continue;
			}

			var title = Parse.PlainText( header[ 0 ] );
			var tableWhere = $"{where} \"{title}\"";

			var dropped = new HashSet<int>();
			for ( var i = 1; i < header.Length; i++ )
			{
				var label = Parse.PlainText( header[ i ] );
				if ( droppedColumns.TryGetValue( ( id, siteCode, label ), out var columnReason ) )
				{
					context.Use( $"column {id} {siteCode} {label}" );
					dropped.Add( i );
					context.Table.Moved( $"{tableWhere} column", string.Join( " | ", schedule.Rows.Select( r => i < r.Length ? r[ i ] : "" ) ), $"Not imported: {columnReason}" );
				}
			}
			var rowsKept = schedule.Rows.Select( r => r.Where( ( _, i ) => !dropped.Contains( i ) ).ToArray() ).ToList();
			header = rowsKept[ 0 ];

			var columns = header.Skip( 1 ).Select( cell =>
			{
				var label = Parse.PlainText( cell );
				if ( levels.Count == 0 )
				{
					return new SourceColumn( label, label == TimeHeading ? null : Slug( label ) );
				}

				var levelName = levelAliases.TryGetValue( label, out var alias ) ? alias : label;
				var key = levels.FirstOrDefault( l => l.Name.Equals( levelName, StringComparison.OrdinalIgnoreCase ) )?.Key;
				if ( key is null )
				{
					context.Table.NotParsed( $"{tableWhere} column", label, "Matches no level of this program; its times are left out" );
				}
				return new SourceColumn( label, key );
			} ).ToList();

			var rows = new List<SourceRow>();
			foreach ( var cells in rowsKept.Skip( 1 ) )
			{
				var labelLines = cells[ 0 ].Split( '\n' );
				var firstLine = Parse.PlainText( labelLines[ 0 ] );
				var rowWhere = $"{tableWhere} row \"{firstLine}\"";

				var special = specialRows.GetValueOrDefault( ( id, siteCode, firstLine ) );
				if ( special is not null )
				{
					context.Use( $"row {id} {siteCode} {firstLine}" );
					context.Table.Moved( rowWhere, cells[ 0 ], $"Special day \"{special}\"; its other label lines are in the reworded Take Note line" );
				}
				else if ( labelLines.Length > 1 )
				{
					context.Table.NotParsed( rowWhere, cells[ 0 ], "The label carries more than a name; row not imported" );
					continue;
				}

				var label = special ?? Parse.PlainText( cells[ 0 ] );
				var days = Parse.LeadingWeekdays( label );
				if ( days is null )
				{
					context.Table.NotParsed( rowWhere, label, "Doesn't start with a weekday or weekday range; row not imported" );
					continue;
				}

				if ( cells.Length - 1 != columns.Count )
				{
					context.Table.NotParsed( rowWhere, string.Join( " | ", cells ), $"{cells.Length - 1} cells for {columns.Count} columns; row not imported" );
					continue;
				}

				var times = new List<List<TimeRange>>();
				foreach ( var cell in cells.Skip( 1 ) )
				{
					var cellTimes = new List<TimeRange>();
					foreach ( var line in cell.Split( '\n' ).Where( l => !string.IsNullOrWhiteSpace( l ) ) )
					{
						if ( Parse.ClockRange( line ) is { } time )
						{
							cellTimes.Add( new TimeRange { Start = time.Start, End = time.End } );
						}
						else
						{
							context.Table.NotParsed( rowWhere, line, "Not \"h:mm - h:mm am/pm\"; time left out" );
						}
					}
					times.Add( cellTimes );
				}
				rows.Add( new SourceRow( label, days, times, special ) );
			}

			timetables.Add( new SourceTable( title, columns, rows ) );
		}

		// A "Time" heading stands for the program itself, as its one level.
		return [ .. timetables.Select( t => t with { Columns = [ .. t.Columns.Select( c => c.LevelKey is null && levels.Count == 0 ? c with { LevelKey = TimeKey } : c ) ] } ) ];
	}

	private const string DefaultSchedule = "Default Schedule";

	private const string TimeHeading = "Time";

	/// <summary>The key of the one level a "Time" heading makes; keys are only compared, never shown.</summary>
	private const string TimeKey = "time";

	private static string Slug( string name ) => KeyPattern().Replace( name.ToLowerInvariant(), "-" ).Trim( '-' );

	private static decimal? Rating( string name ) =>
		RatingPattern().Match( name ) is { Success: true } m ? decimal.Parse( m.Value, CultureInfo.InvariantCulture ) : null;

	private static string Money( int? cents ) => cents is null ? "" : $"${cents.Value / 100m:0.##}";

	private static string Describe( ProgramSchedule schedule ) =>
		$"{schedule.Name}{( schedule.TakeNote is null ? "" : $" [Take Note: {schedule.TakeNote.Replace( "\n", " " )}]" )}\n"
		+ $"Sessions: {( schedule.Sessions.Count == 0 ? "none" : string.Join( "; ", schedule.Sessions.Select( Describe ) ) )}\n"
		+ $"Hours: {string.Join( "; ", schedule.Hours.Select( r => $"{HoursRow.NameOf( r.Days )} {string.Join( " / ", r.Cells.Select( c => $"{c.LevelKey} {string.Join( " + ", c.Times.Select( t => $"{Time( t.Start )}-{Time( t.End )}" ) )}" ) )}" ) )}";

	private static string Describe( ProgramSession session ) =>
		$"{session.Name}: {string.Join( " & ", session.Ranges.Select( Describe ) )}"
		+ ( session.Skips.Count == 0 ? "" : $", skip {string.Join( " & ", session.Skips.Select( Describe ) )}" )
		+ ( session.Notes is null ? "" : $" ({session.Notes.Replace( "\n", " " )})" );

	private static string Describe( DateRange range ) =>
		range.First == range.Last ? Format( range.First ) : $"{Format( range.First )}-{Format( range.Last )}";

	private static string Time( TimeOnly time ) => time.ToString( "H:mm", CultureInfo.InvariantCulture );

	private static string Format( DateOnly date ) => date.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture );

	private sealed class Context( RtcSettings source, TableReport table )
	{
		private readonly HashSet<string> used = [];

		public RtcSettings Source => source;
		public TableReport Table => table;

		public void Use( string approval ) => used.Add( approval );

		public IEnumerable<string> UnusedApprovals() =>
			approvedPrices.Keys.Select( k => $"price {k.Id} {k.Site}" )
				.Concat( membershipNotes.Keys.Select( k => $"membership {k}" ) )
				.Concat( registrationSplits.Keys.Select( k => $"registration {k}" ) )
				.Concat( specialRows.Keys.Select( k => $"row {k.Id} {k.Site} {k.Label}" ) )
				.Concat( addedSpecialRows.Keys.Select( k => $"added row {k.Id} {k.Site}" ) )
				.Concat( rewrittenNotes.Keys.Select( k => $"rewritten {k.Id} {k.Site} {k.Note}" ) )
				.Concat( sessionPlaceholders.Keys.Select( k => $"session {k.Id} {k.Site} {k.Session}" ) )
				.Concat( droppedColumns.Keys.Select( k => $"column {k.Id} {k.Site} {k.Column}" ) )
				.Concat( droppedNotes.Keys.Select( k => $"note {k.Id} {k.Site} {k.Note}" ) )
				.Where( k => !used.Contains( k ) );

		/// <summary>Markdown from source HTML; a tag markdown can't keep is removed and listed as a Guess.</summary>
		public string Markdown( string html, string where )
		{
			var markdown = Parse.Markdown( html );
			if ( markdown.Removed.Count > 0 )
			{
				table.Guess( where, html, $"Stored as \"{markdown.Text}\" ({string.Join( ", ", markdown.Removed )} removed)" );
			}
			return markdown.Text;
		}
	}

	[GeneratedRegex( @"^\s*<b>(?<name>[^<]+)</b>\s*-\s*(?<text>.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline )]
	private static partial Regex LevelPattern();

	[GeneratedRegex( @"[^a-z0-9]+" )]
	private static partial Regex KeyPattern();

	[GeneratedRegex( @"\d+(?:\.\d+)?" )]
	private static partial Regex RatingPattern();

	[GeneratedRegex( @"\((?<extra>[^)]+)\)" )]
	private static partial Regex RowExtraPattern();

	[GeneratedRegex( @"daytime|evening", RegexOptions.IgnoreCase )]
	private static partial Regex DaytimeEveningPattern();

	[GeneratedRegex( @"daytime", RegexOptions.IgnoreCase )]
	private static partial Regex DaytimePattern();

	[GeneratedRegex( @"evening", RegexOptions.IgnoreCase )]
	private static partial Regex EveningPattern();

	[GeneratedRegex( @"^Per\s+(?<unit>[^:]+):\s*\$(?<member>\d+(?:\.\d{2})?)$", RegexOptions.IgnoreCase )]
	private static partial Regex CostOnePricePattern();

	[GeneratedRegex( @"^Per\s+(?<unit>[^:]+):\s*\$(?<member>\d+(?:\.\d{2})?)\s*/\s*members?\s*,\s*\$(?<public>\d+(?:\.\d{2})?)\s*/\s*public$", RegexOptions.IgnoreCase )]
	private static partial Regex CostSlashPattern();

	[GeneratedRegex( @"^Per\s+(?<unit>[^:]+):\s*Members?\s+\$(?<member>\d+(?:\.\d{2})?)\s*,\s*Public\s+\$(?<public>\d+(?:\.\d{2})?)$", RegexOptions.IgnoreCase )]
	private static partial Regex CostWordsPattern();

	[GeneratedRegex( @"^Per\s+(?<unit>[^:]+):\s*Members?\s+free\s*,\s*\$(?<public>\d+(?:\.\d{2})?)\s*/\s*public$", RegexOptions.IgnoreCase )]
	private static partial Regex CostMembersFreePattern();

	[GeneratedRegex( @"^&?\s*(?<first>\d{1,2}/\d{1,2}/\d{4})\s*-\s*(?<last>\d{1,2}/\d{1,2}/\d{4})$" )]
	private static partial Regex RangePattern();

	[GeneratedRegex( @"^\(\s*skip\s+(?<date>[^)]+?)\s*\)$", RegexOptions.IgnoreCase )]
	private static partial Regex SkipDayPattern();

	[GeneratedRegex( @"^No leagues:\s*(?<first>\d{1,2}/\d{1,2}/\d{4})\s*-\s*(?<last>\d{1,2}/\d{1,2}/\d{4})$", RegexOptions.IgnoreCase )]
	private static partial Regex NoLeaguesPattern();

	[GeneratedRegex( @"\d{1,2}/\d{1,2}/\d{2,4}" )]
	private static partial Regex SlashDateAnywherePattern();
}
