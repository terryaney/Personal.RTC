"""Builds RTC Jolly, the Christmas theme's display font, as two layered web fonts.

rtc-jolly.woff2 is the ink: outlines, candy stripes, snow caps and decorations.
rtc-jolly-fill.woff2 is the solid letter shapes, painted behind the ink.

Usage: python build_jolly.py <output folder> [preview.png]
Needs fonttools, brotli, numpy and Pillow.
"""

import math
import sys
from pathlib import Path

import numpy as np
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

UPM = 1000
R = 128
BOX = 3.6
B = 82
T = 618
SX = 1.15
SY = 1.12
TOP = 350 + ( T - 350 ) * SY + R
BOTTOM = 350 - ( 350 - B ) * SY
DECO_SCALE = 1.25
STEP = 3.0
OUTLINE = 40
GAP = 16
SIDE = 24


def arc( cx, cy, rx, ry, a0, a1, n = 40 ):
	return [ ( cx + rx * math.cos( math.radians( a0 + ( a1 - a0 ) * k / n ) ), cy + ry * math.sin( math.radians( a0 + ( a1 - a0 ) * k / n ) ) ) for k in range( n + 1 ) ]


def letters():
	s = {}
	s[ "A" ] = ( 420, [ [ ( 0, B ), ( 160, T ), ( 260, T ), ( 420, B ) ], [ ( 43, 225 ), ( 377, 225 ) ] ] )
	s[ "B" ] = ( 312, [ [ ( 0, B ), ( 0, T ) ], [ ( 0, T ), ( 150, T ) ] + arc( 150, 491.5, 126.5, 126.5, 90, -90 ) + [ ( 0, 365 ) ], [ ( 0, 365 ), ( 170, 365 ) ] + arc( 170, 223.5, 141.5, 141.5, 90, -90 ) + [ ( 0, B ) ] ] )
	s[ "C" ] = ( 340, [ arc( 170, 350, 170, 268, 40, 320 ) ] )
	s[ "D" ] = ( 330, [ [ ( 0, B ), ( 0, T ), ( 90, T ) ] + arc( 90, 350, 240, 268, 90, -90 ) + [ ( 0, B ) ] ] )
	s[ "E" ] = ( 270, [ [ ( 270, T ), ( 0, T ), ( 0, B ), ( 270, B ) ], [ ( 0, 350 ), ( 220, 350 ) ] ] )
	s[ "F" ] = ( 260, [ [ ( 260, T ), ( 0, T ), ( 0, B ) ], [ ( 0, 355 ), ( 210, 355 ) ] ] )
	s[ "G" ] = ( 350, [ arc( 175, 350, 175, 268, 40, 360 ), [ ( 215, 350 ), ( 350, 350 ) ] ] )
	s[ "H" ] = ( 300, [ [ ( 0, B ), ( 0, T ) ], [ ( 300, B ), ( 300, T ) ], [ ( 0, 350 ), ( 300, 350 ) ] ] )
	s[ "I" ] = ( 0, [ [ ( 0, B ), ( 0, T ) ] ] )
	s[ "J" ] = ( 280, [ [ ( 280, T ), ( 280, 250 ) ] + arc( 140, 250, 140, 168, 0, -180 ) ] )
	s[ "K" ] = ( 300, [ [ ( 0, B ), ( 0, T ) ], [ ( 300, T ), ( 10, 350 ), ( 300, B ) ] ] )
	s[ "L" ] = ( 250, [ [ ( 0, T ), ( 0, B ), ( 250, B ) ] ] )
	s[ "M" ] = ( 420, [ [ ( 0, B ), ( 0, T ), ( 210, 300 ), ( 420, T ), ( 420, B ) ] ] )
	s[ "N" ] = ( 320, [ [ ( 0, B ), ( 0, T ), ( 320, B ), ( 320, T ) ] ] )
	s[ "O" ] = ( 380, [ arc( 190, 350, 190, 268, 0, 360, 64 ) ] )
	s[ "P" ] = ( 309, [ [ ( 0, B ), ( 0, T ), ( 150, T ) ] + arc( 150, 459, 159, 159, 90, -90 ) + [ ( 0, 300 ) ] ] )
	s[ "Q" ] = ( 400, s[ "O" ][ 1 ] + [ [ ( 240, 170 ), ( 400, 40 ) ] ] )
	s[ "R" ] = ( 310, s[ "P" ][ 1 ] + [ [ ( 130, 300 ), ( 310, B ) ] ] )
	s[ "S" ] = ( 320, [ arc( 160, 484, 160, 134, 25, 270 ) + arc( 160, 216, 160, 134, 90, -155 ) ] )
	s[ "T" ] = ( 340, [ [ ( 0, T ), ( 340, T ) ], [ ( 170, T ), ( 170, B ) ] ] )
	s[ "U" ] = ( 310, [ [ ( 0, T ), ( 0, 240 ) ] + arc( 155, 240, 155, 158, 180, 360 ) + [ ( 310, T ) ] ] )
	s[ "V" ] = ( 380, [ [ ( 0, T ), ( 150, B ), ( 230, B ), ( 380, T ) ] ] )
	s[ "W" ] = ( 500, [ [ ( 0, T ), ( 100, B ), ( 250, 420 ), ( 400, B ), ( 500, T ) ] ] )
	s[ "X" ] = ( 340, [ [ ( 0, T ), ( 340, B ) ], [ ( 340, T ), ( 0, B ) ] ] )
	s[ "Y" ] = ( 360, [ [ ( 0, T ), ( 180, 330 ), ( 360, T ) ], [ ( 180, 330 ), ( 180, B ) ] ] )
	s[ "Z" ] = ( 300, [ [ ( 0, T ), ( 300, T ), ( 0, B ), ( 300, B ) ] ] )
	s[ "0" ] = ( 300, [ arc( 150, 350, 150, 268, 0, 360, 64 ) ] )
	s[ "1" ] = ( 130, [ [ ( 0, 520 ), ( 130, T ), ( 130, B ) ] ] )
	two = arc( 150, 470, 150, 148, 160, -20 )
	s[ "2" ] = ( 300, [ two + [ ( 0, B ), ( 300, B ) ] ] )
	s[ "3" ] = ( 290, [ arc( 140, 480, 140, 138, 150, -90 ), arc( 140, 220, 150, 138, 90, -150 ), [ ( 100, 350 ), ( 140, 350 ) ] ] )
	s[ "4" ] = ( 320, [ [ ( 230, B ), ( 230, T ), ( 0, 230 ), ( 320, 230 ) ] ] )
	s[ "5" ] = ( 300, [ [ ( 280, T ), ( 30, T ), ( 27, 335 ) ] + arc( 140, 230, 160, 148, 135, -150 ) ] )
	s[ "6" ] = ( 300, [ arc( 150, 230, 150, 148, 0, 360, 48 ), [ ( 0, 230 ), ( 40, 450 ), ( 200, T ) ] ] )
	s[ "7" ] = ( 300, [ [ ( 0, T ), ( 300, T ), ( 90, B ) ] ] )
	s[ "8" ] = ( 300, [ arc( 150, 484, 125, 134, 0, 360, 48 ), arc( 150, 216, 150, 134, 0, 360, 48 ) ] )
	s[ "9" ] = ( 300, [ arc( 150, 470, 150, 148, 0, 360, 48 ), [ ( 300, 470 ), ( 260, 250 ), ( 100, B ) ] ] )
	s[ "." ] = ( 0, [ [ ( 0, B ) ] ] )
	s[ "!" ] = ( 0, [ [ ( 0, T ), ( 0, 300 ) ], [ ( 0, B ) ] ] )
	s[ "?" ] = ( 300, [ arc( 150, 470, 150, 148, 160, -60 ) + [ ( 150, 290 ) ], [ ( 150, B ) ] ] )
	s[ "," ] = ( 40, [ [ ( 40, B ), ( 0, -40 ) ] ] )
	s[ "-" ] = ( 180, [ [ ( 0, 330 ), ( 180, 330 ) ] ] )
	s[ "'" ] = ( 0, [ [ ( 0, T ), ( 0, 520 ) ] ] )
	s[ ":" ] = ( 0, [ [ ( 0, B ) ], [ ( 0, 400 ) ] ] )
	return s


DECOR = {
	"A": ( "snow", ), "B": ( "bow", 150 ), "C": ( "hat", 170 ), "D": ( "snow", ), "E": ( "holly", 120 ), "F": ( "bow", 130 ),
	"G": ( "snow", ), "H": ( "snow", ), "I": ( "star", 0 ), "J": ( "hat", 280 ), "K": ( "snow", ), "L": ( "holly", 0 ),
	"M": ( "antlers", 0, 420 ), "N": ( "snow", ), "O": ( "holly", 190 ), "P": ( "snow", ), "Q": ( "snow", ), "R": ( "hat", 90 ),
	"S": ( "snow", ), "T": ( "bow", 170 ), "U": ( "snow", ), "V": ( "snow", ), "W": ( "snow", ), "X": ( "snow", ),
	"Y": ( "snow", ), "Z": ( "snow", ),
}


class Grid:
	def __init__( self, x0, x1, y0, y1 ):
		self.x0, self.y0 = x0, y0
		xs = np.arange( x0, x1 + STEP, STEP )
		ys = np.arange( y0, y1 + STEP, STEP )
		self.X, self.Y = np.meshgrid( xs, ys )


def norm( dx, dy, p ):
	if p == 2:
		return np.hypot( dx, dy )
	return np.power( np.abs( dx ) ** p + np.abs( dy ) ** p, 1 / p )


def seg_dist( X, Y, a, b, p = 2 ):
	ax, ay = a
	bx, by = b
	dx, dy = bx - ax, by - ay
	len2 = dx * dx + dy * dy
	if len2 == 0:
		return norm( X - ax, Y - ay, p )
	t = np.clip( ( ( X - ax ) * dx + ( Y - ay ) * dy ) / len2, 0, 1 )
	return norm( X - ax - t * dx, Y - ay - t * dy, p )


def lines_dist( X, Y, polylines, p = 2 ):
	d = np.full( X.shape, 1e9 )
	for line in polylines:
		if len( line ) == 1:
			d = np.minimum( d, norm( X - line[ 0 ][ 0 ], Y - line[ 0 ][ 1 ], p ) )
		for a, b in zip( line, line[ 1: ] ):
			d = np.minimum( d, seg_dist( X, Y, a, b, p ) )
	return d


def poly_sdf( X, Y, pts ):
	d = np.full( X.shape, 1e9 )
	inside = np.zeros( X.shape, dtype = bool )
	n = len( pts )
	for k in range( n ):
		a = pts[ k ]
		b = pts[ ( k + 1 ) % n ]
		d = np.minimum( d, seg_dist( X, Y, a, b ) )
		cond = ( a[ 1 ] > Y ) != ( b[ 1 ] > Y )
		with np.errstate( divide = "ignore", invalid = "ignore" ):
			xint = a[ 0 ] + ( Y - a[ 1 ] ) * ( b[ 0 ] - a[ 0 ] ) / ( b[ 1 ] - a[ 1 ] )
		inside ^= cond & ( X < xint )
	return np.where( inside, -d, d )


def ring( sdf, width = OUTLINE ):
	return np.maximum( sdf, -( sdf + width ) )


def transform( pts, ox, oy, angle = 0.0, sx = 1.0 ):
	c, s = math.cos( math.radians( angle ) ), math.sin( math.radians( angle ) )
	return [ ( ox + c * x * sx - s * y, oy + s * x * sx + c * y ) for x, y in pts ]


def quad( p0, p1, p2, n = 16 ):
	return [ ( ( 1 - t ) ** 2 * p0[ 0 ] + 2 * ( 1 - t ) * t * p1[ 0 ] + t * t * p2[ 0 ], ( 1 - t ) ** 2 * p0[ 1 ] + 2 * ( 1 - t ) * t * p1[ 1 ] + t * t * p2[ 1 ] ) for t in ( k / n for k in range( n + 1 ) ) ]


def rounded_box( w, h, r, n = 8 ):
	pts = []
	for cx, cy, a0 in ( ( w - r, h - r, 0 ), ( -w + r, h - r, 90 ), ( -w + r, -h + r, 180 ), ( w - r, -h + r, 270 ) ):
		pts += arc( cx, cy, r, r, a0, a0 + 90, n )
	return pts


def hat( g, ax ):
	X, Y = g.X, g.Y
	ay = TOP - 34
	angle = -14
	cone = quad( ( -118, 10 ), ( -70, 250 ), ( 70, 280 ), 20 ) + quad( ( 70, 280 ), ( 160, 290 ), ( 190, 160 ), 14 )[ 1: ] + quad( ( 190, 160 ), ( 150, 120 ), ( 122, 10 ), 12 )[ 1: ]
	cone_sdf = poly_sdf( X, Y, transform( cone, ax, ay, angle ) )
	brim_sdf = poly_sdf( X, Y, transform( rounded_box( 152, 44, 40 ), ax, ay, angle ) )
	px, py = transform( [ ( 192, 158 ) ], ax, ay, angle )[ 0 ]
	pom_sdf = np.hypot( X - px, Y - py ) - 52
	fill = np.minimum( np.minimum( cone_sdf, brim_sdf ), pom_sdf )
	crease = lines_dist( X, Y, [ transform( quad( ( 40, 230 ), ( 80, 150 ), ( 60, 60 ), 10 ), ax, ay, angle ) ] ) - 7
	cone_ink = np.maximum( np.maximum( np.maximum( cone_sdf, GAP - brim_sdf ), GAP - pom_sdf ), -crease )
	ink = np.minimum( np.minimum( cone_ink, ring( brim_sdf ) ), ring( pom_sdf ) )
	return ink, fill


def bow( g, ax ):
	X, Y = g.X, g.Y
	ay = TOP - 10
	loops = []
	for side in ( -1, 1 ):
		loop = [ ( math.cos( math.radians( a ) ) * 84, math.sin( math.radians( a ) ) * 50 ) for a in range( 0, 360, 6 ) ]
		loops.append( poly_sdf( X, Y, transform( loop, ax + side * 82, ay + 48, side * 22 ) ) )
	knot = np.hypot( X - ax, Y - ( ay + 34 ) ) - 36
	tails = lines_dist( X, Y, [ [ ( ax - 14, ay + 20 ), ( ax - 46, ay - 40 ), ( ax - 70, ay - 100 ) ], [ ( ax + 14, ay + 20 ), ( ax + 50, ay - 40 ), ( ax + 76, ay - 94 ) ] ] ) - 20
	folds = lines_dist( X, Y, [ [ ( ax - 40, ay + 40 ), ( ax - 110, ay + 58 ) ], [ ( ax + 40, ay + 40 ), ( ax + 110, ay + 58 ) ] ] ) - 7
	fill = np.minimum( np.minimum( np.minimum( loops[ 0 ], loops[ 1 ] ), knot ), tails )
	loop_ink = np.maximum( np.minimum( ring( loops[ 0 ] ), ring( loops[ 1 ] ) ), GAP - knot )
	loop_ink = np.minimum( loop_ink, np.maximum( folds, np.minimum( loops[ 0 ], loops[ 1 ] ) ) )
	ink = np.minimum( np.minimum( loop_ink, knot ), np.maximum( tails, GAP - knot ) )
	ink = np.minimum( ink, knot )
	return ink, np.minimum( fill, tails )


def antlers( g, *bases ):
	X, Y = g.X, g.Y
	paths = []
	for k, bx in enumerate( bases ):
		s = -1 if k == 0 and len( bases ) > 1 else 1
		by = TOP - 30
		beam = [ ( 0, 0 ), ( 22, 110 ), ( 70, 200 ), ( 92, 290 ) ]
		tines = [ [ ( 26, 125 ), ( -24, 210 ) ], [ ( 62, 188 ), ( 40, 280 ) ], [ ( 48, 160 ), ( 140, 196 ) ] ]
		for line in [ beam ] + tines:
			paths.append( [ ( bx + s * x, by + y ) for x, y in line ] )
	fill = lines_dist( X, Y, paths ) - 20
	return fill, fill


def holly( g, ax ):
	X, Y = g.X, g.Y
	ay = TOP - 26
	ink = np.full( X.shape, 1e9 )
	fill = np.full( X.shape, 1e9 )
	for angle in ( 152, 28 ):
		L, W = 200, 64
		top = []
		bottom = []
		for k in range( 41 ):
			u = L * k / 40
			w = W * math.sin( math.pi * u / L ) ** .8 - 16 * abs( math.sin( 3.5 * math.pi * u / L ) )
			w = max( w, 0 )
			top.append( ( u, w ) )
			bottom.append( ( u, -w ) )
		leaf = poly_sdf( X, Y, transform( top + bottom[ ::-1 ], ax, ay, angle ) )
		vein = lines_dist( X, Y, [ transform( [ ( 30, 0 ), ( 170, 0 ) ], ax, ay, angle ) ] ) - 7
		fill = np.minimum( fill, leaf )
		ink = np.minimum( ink, np.maximum( leaf, -vein ) )
	for bx, by in ( ( -30, 18 ), ( 30, 18 ), ( 0, 62 ) ):
		berry = np.hypot( X - ( ax + bx ), Y - ( ay + by ) ) - 34
		shine = np.hypot( X - ( ax + bx - 10 ), Y - ( ay + by + 10 ) ) - 8
		ink = np.maximum( ink, GAP - berry )
		ink = np.minimum( ink, np.maximum( berry, -shine ) )
		fill = np.minimum( fill, berry )
	return ink, fill


def star( g, ax ):
	X, Y = g.X, g.Y
	cy = TOP + 70
	pts = []
	for k in range( 10 ):
		a = math.radians( 90 + k * 36 )
		r = 104 if k % 2 == 0 else 44
		pts.append( ( ax + r * math.cos( a ), cy + r * math.sin( a ) ) )
	sdf = poly_sdf( X, Y, pts )
	inner = poly_sdf( X, Y, [ ( ax + ( x - ax ) * .42, cy + ( y - cy ) * .42 ) for x, y in pts ] )
	ink = np.minimum( ring( sdf ), inner )
	sparkle = lines_dist( X, Y, [ [ ( ax - 150, cy + 40 ), ( ax - 150, cy + 90 ) ], [ ( ax - 175, cy + 65 ), ( ax - 125, cy + 65 ) ], [ ( ax + 145, cy - 30 ), ( ax + 145, cy + 14 ) ], [ ( ax + 123, cy - 8 ), ( ax + 167, cy - 8 ) ] ] ) - 9
	return np.minimum( ink, sparkle ), np.minimum( sdf, sparkle )


def hatch( X, Y, angle, period, width ):
	v = X * math.cos( math.radians( angle ) ) + Y * math.sin( math.radians( angle ) )
	return np.abs( np.mod( v, period ) - period / 2 ) - width / 2


STYLE = dict( zip( "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789", "dpppspsdspsdspdpspspdsspsp" + "pspdpspdsp" ) )


def slit( cx, cy, rx, ry ):
	return arc( cx, cy, rx, ry, 0, 360, 32 )[ :-1 ]


COUNTERS = {
	"A": [ [ ( 180, 350 ), ( 240, 350 ), ( 210, 450 ) ] ],
	"B": [ slit( 92, 491, 62, 17 ), slit( 105, 223, 74, 24 ) ],
	"O": [ slit( 190, 350, 62, 142 ) ],
	"Q": [ slit( 190, 350, 62, 142 ) ],
	"0": [ slit( 150, 350, 40, 142 ) ],
	"D": [ slit( 135, 350, 56, 124 ) ],
	"4": [ [ ( 140, 352 ), ( 200, 352 ), ( 200, 450 ) ] ],
	"8": [ slit( 150, 484, 34, 18 ), slit( 150, 216, 44, 22 ) ],
}


class Scaled:
	def __init__( self, g, cx, cy, s ):
		self.X = cx + ( g.X - cx ) / s
		self.Y = cy + ( g.Y - cy ) / s


def glyph_fields( ch, width, polylines, decor, style ):
	ox = R + SIDE
	width = width * SX
	lines = [ [ ( x * SX + ox, 350 + ( y - 350 ) * SY ) for x, y in line ] for line in polylines ]
	advance = width + 2 * ( R + SIDE )
	g = Grid( -300, advance + 300, -220, 1260 )
	X, Y = g.X, g.Y
	wobble = 4 * np.sin( X / 83 + Y / 109 ) * np.cos( Y / 71 - X / 127 )
	body = lines_dist( X, Y, lines, BOX ) - R + wobble
	if ch in "OQ0D":
		hole = slit( 190, 350, 190, 268 ) if ch in "OQ" else slit( 150, 350, 150, 268 ) if ch == "0" else [ ( 0, B ), ( 0, T ), ( 90, T ) ] + arc( 90, 350, 240, 268, 90, -90 )
		body = np.minimum( body, poly_sdf( X, Y, [ ( x * SX + ox, 350 + ( y - 350 ) * SY ) for x, y in hole ] ) )
	for counter in COUNTERS.get( ch, [] ):
		body = np.maximum( body, -poly_sdf( X, Y, [ ( x * SX + ox, 350 + ( y - 350 ) * SY ) for x, y in counter ] ) )
	outline = ring( body )
	interior = body + OUTLINE + 2
	if style == "stripes":
		band = np.abs( np.mod( ( X + Y ) / math.sqrt( 2 ), 250 ) - 125 ) - 54
		stripes = np.minimum( np.abs( band ) - 8, np.maximum( band, hatch( X, Y, 62, 17, 4.5 ) ) )
	elif style == "dots":
		size = 160
		row = np.floor( Y / size )
		stripes = np.hypot( np.mod( X + np.mod( row, 2 ) * size / 2, size ) - size / 2, np.mod( Y, size ) - size / 2 ) - 27
		interior = interior + 10
	else:
		shifted = lines_dist( X + 56, Y - 56, lines, BOX ) - R + wobble
		stripes = np.maximum( np.maximum( body, -shifted ), hatch( X, Y, 45, 16, 5 ) )
	stripes = np.maximum( stripes, interior )
	ink = np.minimum( outline, stripes )
	fill = body
	kind = decor[ 0 ] if decor else None
	if kind == "snow":
		phase = width * .37
		snow_y = TOP - 190 + 18 * np.sin( ( X + phase ) / 38 )
		for drip in ( .2, .55, .85 ):
			snow_y = snow_y - 52 * np.exp( -( ( X - ( ox + width * drip ) ) / 30 ) ** 2 )
		above = Y - snow_y
		body = np.minimum( body, np.maximum( body - 22, -above ) )
		outline = ring( body )
		fill = body
		ink = np.minimum( outline, np.maximum( stripes, above + OUTLINE / 2 ) )
		ink = np.minimum( ink, np.maximum( np.abs( above ) - OUTLINE / 2, body + OUTLINE * .5 ) )
	elif kind:
		builder = { "hat": hat, "bow": bow, "antlers": antlers, "holly": holly, "star": star }[ kind ]
		cx, cy = ox + width / 2, TOP
		deco_ink, deco_fill = builder( Scaled( g, cx, cy, DECO_SCALE ), *[ cx + ( ox + a * SX - cx ) / DECO_SCALE for a in decor[ 1: ] ] )
		deco_ink, deco_fill = deco_ink * DECO_SCALE, deco_fill * DECO_SCALE
		ink = np.minimum( np.maximum( ink, GAP - deco_fill ), deco_ink )
		fill = np.minimum( fill, deco_fill )
	return g, ink, fill, advance


def trace( g, f ):
	f = np.where( f == 0, 1e-6, f )
	f = np.pad( f, 1, constant_values = 1e3 )
	x0, y0 = g.x0 - STEP, g.y0 - STEP
	inside = f < 0
	rows, cols = f.shape
	code = inside[ :-1, :-1 ].astype( np.uint8 ) | ( inside[ :-1, 1: ] << 1 ) | ( inside[ 1:, 1: ] << 2 ) | ( inside[ 1:, :-1 ] << 3 )
	active = np.argwhere( ( code != 0 ) & ( code != 15 ) )

	def point( key ):
		kind, i, j = key
		if kind == "h":
			a, b = f[ j, i ], f[ j, i + 1 ]
			t = a / ( a - b )
			return ( x0 + ( i + t ) * STEP, y0 + j * STEP )
		a, b = f[ j, i ], f[ j + 1, i ]
		t = a / ( a - b )
		return ( x0 + i * STEP, y0 + ( j + t ) * STEP )

	nxt = {}
	for j, i in active:
		corners = [ ( i, j ), ( i + 1, j ), ( i + 1, j + 1 ), ( i, j + 1 ) ]
		edges = [ ( "h", i, j ), ( "v", i + 1, j ), ( "h", i, j + 1 ), ( "v", i, j ) ]
		crossings = []
		for k in range( 4 ):
			a = corners[ k ]
			b = corners[ ( k + 1 ) % 4 ]
			ia, ib = inside[ a[ 1 ], a[ 0 ] ], inside[ b[ 1 ], b[ 0 ] ]
			if ia != ib:
				crossings.append( ( "B" if ia else "A", edges[ k ] ) )
		n = len( crossings )
		center_inside = ( f[ j, i ] + f[ j, i + 1 ] + f[ j + 1, i + 1 ] + f[ j + 1, i ] ) < 0
		for k, ( kind, key ) in enumerate( crossings ):
			if kind != "B":
				continue
			if n == 4 and center_inside:
				partner = crossings[ ( k + 1 ) % n ]
			else:
				partner = crossings[ ( k - 1 ) % n ]
			nxt[ key ] = partner[ 1 ]

	contours = []
	seen = set()
	for start in list( nxt ):
		if start in seen:
			continue
		loop = []
		key = start
		while key not in seen:
			seen.add( key )
			loop.append( point( key ) )
			key = nxt[ key ]
		if len( loop ) >= 3:
			contours.append( loop )
	return contours


def rdp( pts, eps ):
	if len( pts ) < 3:
		return pts
	stack = [ ( 0, len( pts ) - 1 ) ]
	keep = [ False ] * len( pts )
	keep[ 0 ] = keep[ -1 ] = True
	while stack:
		s, e = stack.pop()
		ax, ay = pts[ s ]
		bx, by = pts[ e ]
		dx, dy = bx - ax, by - ay
		norm = math.hypot( dx, dy ) or 1e-9
		best, idx = -1, -1
		for k in range( s + 1, e ):
			px, py = pts[ k ]
			d = abs( dy * ( px - ax ) - dx * ( py - ay ) ) / norm
			if d > best:
				best, idx = d, k
		if best > eps:
			keep[ idx ] = True
			stack += [ ( s, idx ), ( idx, e ) ]
	return [ p for p, k in zip( pts, keep ) if k ]


def simplify( loop, eps = .9 ):
	far = max( range( len( loop ) ), key = lambda k: ( loop[ k ][ 0 ] - loop[ 0 ][ 0 ] ) ** 2 + ( loop[ k ][ 1 ] - loop[ 0 ][ 1 ] ) ** 2 )
	first = rdp( loop[ :far + 1 ], eps )
	second = rdp( loop[ far: ] + [ loop[ 0 ] ], eps )
	pts = first[ :-1 ] + second[ :-1 ]
	out = []
	for x, y in pts:
		p = ( round( x ), round( y ) )
		if not out or out[ -1 ] != p:
			out.append( p )
	if len( out ) > 1 and out[ 0 ] == out[ -1 ]:
		out.pop()
	return out


def area( pts ):
	return sum( pts[ k ][ 0 ] * pts[ ( k + 1 ) % len( pts ) ][ 1 ] - pts[ ( k + 1 ) % len( pts ) ][ 0 ] * pts[ k ][ 1 ] for k in range( len( pts ) ) ) / 2


def draw( contours ):
	pen = TTGlyphPen( None )
	for loop in contours:
		pts = simplify( loop )
		if len( pts ) < 3 or abs( area( pts ) ) < 40:
			continue
		pts = [ ( x, round( y + R - BOTTOM ) ) for x, y in pts[ ::-1 ] ]
		pen.moveTo( pts[ 0 ] )
		for p in pts[ 1: ]:
			pen.lineTo( p )
		pen.closePath()
	return pen.glyph()


def build( out_dir, preview = None ):
	shapes = letters()
	names = { " ": "space", ".": "period", "!": "exclam", "?": "question", ",": "comma", "-": "hyphen", "'": "quotesingle", ":": "colon" }
	names.update( { d: n for d, n in zip( "0123456789", [ "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" ] ) } )
	order = [ ".notdef", "space" ]
	ink_glyphs = { ".notdef": TTGlyphPen( None ).glyph(), "space": TTGlyphPen( None ).glyph() }
	fill_glyphs = dict( ink_glyphs )
	metrics = { ".notdef": ( 400, 0 ), "space": ( 260, 0 ) }
	cmap = { 32: "space", 160: "space" }
	rasters = {}
	for ch, ( width, polylines ) in shapes.items():
		name = names.get( ch, ch )
		g, ink, fill, advance = glyph_fields( ch, width, polylines, DECOR.get( ch ), { "d": "dots", "s": "stripes" }.get( STYLE.get( ch ), "plain" ) )
		ink_glyphs[ name ] = draw( trace( g, ink ) )
		fill_glyphs[ name ] = draw( trace( g, fill ) )
		ink_glyphs[ name ].recalcBounds( None )
		metrics[ name ] = ( int( advance ), 0 )
		order.append( name )
		cmap[ ord( ch ) ] = name
		if ch.isalpha():
			cmap[ ord( ch.lower() ) ] = name
		rasters[ ch ] = ( g, ink < 0, fill < 0, advance )
		print( ch, end = " ", flush = True )
	print()

	for layer, glyphs, family in ( ( "rtc-jolly", ink_glyphs, "RTC Jolly" ), ( "rtc-jolly-fill", fill_glyphs, "RTC Jolly Fill" ) ):
		fb = FontBuilder( UPM, isTTF = True )
		fb.setupGlyphOrder( order )
		fb.setupCharacterMap( cmap )
		fb.setupGlyf( glyphs )
		glyf = fb.font[ "glyf" ]
		fb.setupHorizontalMetrics( { n: ( metrics[ n ][ 0 ], getattr( glyf[ n ], "xMin", 0 ) ) for n in order } )
		fb.setupHorizontalHeader( ascent = 1000, descent = -200 )
		fb.setupNameTable( { "familyName": family, "styleName": "Regular", "copyright": "Original drawing for the Rockwood Tennis Club site" } )
		fb.setupOS2( sTypoAscender = 1000, sTypoDescender = -200, usWinAscent = 1150, usWinDescent = 250, sCapHeight = 700, sxHeight = 700 )
		fb.setupPost()
		fb.font.save( Path( out_dir ) / f"{layer}.ttf" )
		fb.font.flavor = "woff2"
		fb.font.save( Path( out_dir ) / f"{layer}.woff2" )

	if preview:
		render_preview( rasters, preview )


def render_preview( rasters, path ):
	from PIL import Image
	text = [ "CHRISTMAS PARTY", "ABCDEFGHIJKLM", "NOPQRSTUVWXYZ", "0123456789 .!?,-':" ]
	scale = 1 / STEP
	rows = []
	for line in text:
		total = sum( ( rasters[ c ][ 3 ] if c != " " else 260 ) for c in line )
		w = int( ( total + 600 ) * scale )
		h = int( 1340 * scale )
		img = np.full( ( h, w, 3 ), ( 255, 248, 237 ), dtype = np.uint8 )
		pen = 300
		for c in line:
			if c == " ":
				pen += 260
				continue
			g, ink, fill, advance = rasters[ c ]
			gh, gw = ink.shape
			ox = int( ( pen + g.x0 ) * scale )
			for mask, color in ( ( fill, ( 255, 255, 255 ) ), ( ink, ( 201, 21, 45 ) ) ):
				m = mask[ ::-1, : ]
				x1 = min( ox + gw, w )
				sub = img[ 0:min( gh, h ), max( ox, 0 ):x1 ]
				mm = m[ 0:sub.shape[ 0 ], max( -ox, 0 ):max( -ox, 0 ) + sub.shape[ 1 ] ]
				sub[ mm ] = color
			pen += advance
		rows.append( img )
	width = max( r.shape[ 1 ] for r in rows )
	sheet = np.vstack( [ np.pad( r, ( ( 0, 0 ), ( 0, width - r.shape[ 1 ] ), ( 0, 0 ) ), constant_values = 255 ) for r in rows ] )
	Image.fromarray( sheet ).save( path )


if __name__ == "__main__":
	build( sys.argv[ 1 ], sys.argv[ 2 ] if len( sys.argv ) > 2 else None )
