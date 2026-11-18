using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Rtc.Web.Pages.Admin.Forms;

/// <summary>After binding, replaces every error on a field that has a <see cref="RuleAttribute"/> with that rule's message.</summary>
public sealed class RuleMessagesFilter : IPageFilter
{
	public void OnPageHandlerSelected( PageHandlerSelectedContext context ) { }

	public void OnPageHandlerExecuting( PageHandlerExecutingContext context )
	{
		var modelState = context.ModelState;
		if ( modelState.IsValid || context.HandlerInstance is null )
		{
			return;
		}

		var root = context.HttpContext.RequestServices.GetRequiredService<IModelMetadataProvider>()
			.GetMetadataForType( context.HandlerInstance.GetType() );

		foreach ( var key in modelState.Where( e => e.Value is { Errors.Count: > 0 } ).Select( e => e.Key ).ToList() )
		{
			if ( FormFields.Find( root, key ) is { } field && FormFields.Rule( field.Metadata ) is { } rule )
			{
				modelState[ key ]!.Errors.Clear();
				modelState.AddModelError( key, rule );
			}
		}
	}

	public void OnPageHandlerExecuted( PageHandlerExecutedContext context ) { }
}
