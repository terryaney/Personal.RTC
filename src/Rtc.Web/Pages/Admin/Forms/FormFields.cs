using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace Rtc.Web.Pages.Admin.Forms;

public static class FormFields
{
	public sealed record Field( ModelMetadata Metadata, string Order );

	/// <summary>Finds the property behind a ModelState key such as <c>Input.CourtRate</c> or <c>Input.Rows[2].Name</c>; null for a form-level key.</summary>
	public static Field? Find( ModelMetadata root, string key )
	{
		if ( key.Length == 0 )
		{
			return null;
		}

		var metadata = root;
		var order = new List<string>();
		foreach ( var part in key.Split( '.' ) )
		{
			var bracket = part.IndexOf( '[' );
			var property = metadata.Properties[ bracket < 0 ? part : part[ ..bracket ] ];
			if ( property is null )
			{
				return null;
			}

			order.Add( metadata.Properties.ToList().IndexOf( property ).ToString( "D3" ) );
			metadata = property;

			if ( bracket >= 0 )
			{
				if ( metadata.ElementMetadata is null )
				{
					return null;
				}
				order.Add( part[ ( bracket + 1 ).. ].TrimEnd( ']' ).PadLeft( 5, '0' ) );
				metadata = metadata.ElementMetadata;
			}
		}

		return new Field( metadata, string.Join( '.', order ) );
	}

	public static string? Rule( ModelMetadata metadata ) => Attribute<RuleAttribute>( metadata )?.Message;

	public static string SummaryLabel( ModelMetadata metadata ) =>
		Attribute<SummaryLabelAttribute>( metadata )?.Label ?? metadata.GetDisplayName();

	private static T? Attribute<T>( ModelMetadata metadata ) where T : Attribute =>
		( metadata as DefaultModelMetadata )?.Attributes.PropertyAttributes?.OfType<T>().FirstOrDefault();
}
