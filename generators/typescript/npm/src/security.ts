import type { AdapterRequestArgs } from './inputs-outputs';
import type { RequestConversions, SecurityRequirement } from './types';

/** Where a security scheme's credential is sent */
export type SecuritySchemeLocation =
	| { readonly in: 'header' | 'query' | 'cookie'; readonly name: string }
	| { readonly in: 'authorization'; readonly scheme: string };

export type SecuritySchemes = Readonly<Record<string, SecuritySchemeLocation>>;

/** Credentials keyed by security scheme name; unset schemes are not sent */
export type SecurityCredentials<TSchemes extends SecuritySchemes> = {
	readonly [K in keyof TSchemes]?: string | null;
};

/**
 * Wraps request conversions so that each sends the credentials its security
 * requirements name. For an operation with alternative requirements, the
 * first alternative with every credential set is sent.
 */
export function withSecurityCredentials<
	T extends RequestConversions,
	TSchemes extends SecuritySchemes,
>(
	operations: T,
	schemes: TSchemes,
	credentials: SecurityCredentials<TSchemes>,
): T {
	const result: Record<string, T[keyof T]> = {};
	for (const [key, conversion] of Object.entries(operations)) {
		const security = conversion.security;
		if (!security) {
			result[key] = conversion as T[keyof T];
			continue;
		}
		const request = conversion.request as (
			...args: unknown[]
		) => AdapterRequestArgs;
		result[key] = {
			...conversion,
			request: (...args: unknown[]) =>
				applyCredentials(request(...args), security, schemes, credentials),
		} as T[keyof T];
	}
	return result as unknown as T;
}

function applyCredentials<TSchemes extends SecuritySchemes>(
	request: AdapterRequestArgs,
	alternatives: readonly SecurityRequirement[],
	schemes: TSchemes,
	credentials: SecurityCredentials<TSchemes>,
): AdapterRequestArgs {
	const credentialFor = (scheme: string) =>
		(credentials as Record<string, string | null | undefined>)[scheme];
	// An empty alternative means the operation can be called without credentials; it never prevents sending credentials for a later one
	const alternative = alternatives
		.map((requirement) => Object.keys(requirement))
		.find(
			(schemeNames) =>
				schemeNames.length > 0 &&
				schemeNames.every(
					(scheme) => scheme in schemes && credentialFor(scheme) != null,
				),
		);
	if (!alternative) return request;

	let path = request.path;
	const headers = { ...request.headers };
	for (const schemeName of alternative) {
		const scheme = schemes[schemeName];
		const credential = credentialFor(schemeName) as string;
		switch (scheme.in) {
			case 'header':
				headers[scheme.name] = credential;
				break;
			case 'query': {
				const separator =
					path.endsWith('?') || path.endsWith('&')
						? ''
						: path.includes('?')
							? '&'
							: '?';
				path += `${separator}${encodeURIComponent(scheme.name)}=${encodeURIComponent(credential)}`;
				break;
			}
			case 'cookie': {
				const cookie = `${scheme.name}=${encodeURIComponent(credential)}`;
				headers['Cookie'] = headers['Cookie']
					? `${headers['Cookie']}; ${cookie}`
					: cookie;
				break;
			}
			case 'authorization':
				headers['Authorization'] = `${scheme.scheme} ${credential}`;
				break;
		}
	}
	return { ...request, path, headers };
}
