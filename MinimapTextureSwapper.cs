using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;
using UnityObject = UnityEngine.Object;

namespace TinyBarnMHL
{
	// Token: 0x02000005 RID: 5
	public class MinimapTextureSwapper : MonoBehaviour
	{
		// Token: 0x06000011 RID: 17 RVA: 0x0000286D File Offset: 0x00000A6D
		private void OnEnable()
		{
			this.appliedRinkName = null;
			this.hasSwapped = false;
			this.nextCheckTime = 0f;
		}

		public void ReapplyTextures()
		{
			this.hasSwapped = false;
			this.appliedRinkName = null;
			this.nextCheckTime = 0f;
		}

		private void Update()
		{
			using (MHLPerformanceDiagnostics.Measure(MHLPerformanceMetric.MinimapUpdate))
				UpdateCore();
		}

		private void UpdateCore()
		{
			if (Time.unscaledTime < this.nextCheckTime)
			{
				return;
			}

			this.nextCheckTime = Time.unscaledTime + 0.5f;
			string rinkName = this.FindActiveRinkName();
			if (!string.IsNullOrEmpty(rinkName) && !string.Equals(rinkName, this.appliedRinkName, StringComparison.OrdinalIgnoreCase))
			{
				this.hasSwapped = false;
				this.SwapTextures(rinkName);
			}
		}

		private void OnDisable()
		{
			if (this.hasSwapped)
			{
				RestoreOriginalMinimap();
				this.hasSwapped = false;   // <-- add this
			}
		}

		private string FindActiveRinkName()
		{
			using (MHLPerformanceDiagnostics.Measure(MHLPerformanceMetric.MinimapRinkLookup))
				return FindActiveRinkNameCore();
		}

		private string FindActiveRinkNameCore()
		{
			return RinkContext.HasActiveRink ? RinkContext.ActiveRinkName : null;
		}

		// Token: 0x06000014 RID: 20 RVA: 0x000028E8 File Offset: 0x00000AE8
		private bool HasMinimapUi()
		{
			return this.FindUIForegroundOrBackground() != null;
		}

		// Token: 0x06000015 RID: 21 RVA: 0x00002904 File Offset: 0x00000B04
		private void SwapTextures(string rinkName)
		{
			if (this.hasSwapped && string.Equals(rinkName, this.appliedRinkName, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			if (!this.HasMinimapUi())
			{
				return;
			}

			string directoryName = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
				bool flag2 = string.IsNullOrEmpty(directoryName);
				if (flag2)
				{
					Debug.LogWarning("[TinyBarnStubby] Could not resolve mod directory for minimap textures.");
				}
				else
				{
					string textureSuffix = string.Equals(rinkName, "Smallrink", StringComparison.OrdinalIgnoreCase) ? "Stubby" : string.Equals(rinkName, "CircleRink", StringComparison.OrdinalIgnoreCase) ? "Circle" : "Square";
					Texture2D texture2D = string.Equals(textureSuffix, "Square", StringComparison.OrdinalIgnoreCase)
						? MinimapTextureSwapper.LoadTextureFromModFolder(directoryName, "minimap_foreground_Square", "minimap_foreground_Sqaure")
						: MinimapTextureSwapper.LoadTextureFromModFolder(directoryName, "minimap_foreground_" + textureSuffix);
					Texture2D texture2D2 = MinimapTextureSwapper.LoadTextureFromModFolder(directoryName, "minimap_background_" + textureSuffix);
					bool flag3 = texture2D == null || texture2D2 == null;
					if (flag3)
					{
						Debug.LogWarning("[TinyBarnStubby] Minimap textures missing for " + rinkName + ": " + Path.Combine(directoryName, "minimap_foreground_" + textureSuffix + ".png") + " | " + Path.Combine(directoryName, "minimap_background_" + textureSuffix + ".png"));
					}
					else
					{
						bool flag4 = false;
						flag4 |= this.SwapMinimapUiElements(texture2D, texture2D2);
						flag4 |= this.SwapLegacyGameObjects(texture2D, texture2D2);
						bool flag5 = flag4;
						if (flag5)
						{
							this.hasSwapped = true;
							this.appliedRinkName = rinkName;
							Debug.Log("[TinyBarnStubby] Minimap textures swapped for " + rinkName + ".");
						}
					}
				}
		}

		// Token: 0x06000016 RID: 22 RVA: 0x000029DC File Offset: 0x00000BDC
		private bool SwapMinimapUiElements(Texture2D foregroundTexture, Texture2D backgroundTexture)
		{
			bool flag = false;
			foreach (UIMinimap minimapView in UnityObject.FindObjectsByType<UIMinimap>())
			{
				if (minimapView == null)
				{
					continue;
				}

				VisualElement foreground = GetMinimapVisualElement(MinimapForegroundField, minimapView);
				VisualElement background = GetMinimapVisualElement(MinimapBackgroundField, minimapView);
				if (foreground != null)
				{
					ApplyBackgroundImage(foreground, foregroundTexture);
					flag = true;
				}
				if (background != null)
				{
					ApplyBackgroundImage(background, backgroundTexture);
					flag = true;
				}
			}
			if (flag)
			{
				Debug.Log("[TinyBarnStubby] Swapped current UIMinimap foreground/background.");
				return true;
			}

			UIDocument[] array = UnityObject.FindObjectsByType<UIDocument>();
			bool flag2 = array == null || array.Length == 0;
			bool result;
			if (flag2)
			{
				result = false;
			}
			else
			{
				foreach (UIDocument uidocument in array)
				{
					bool flag3 = uidocument == null;
					if (!flag3)
					{
						VisualElement rootVisualElement = uidocument.rootVisualElement;
						bool flag4 = rootVisualElement == null;
						if (!flag4)
						{
							// Try original query pattern used by the working implementation
							VisualElement view = rootVisualElement.Query<VisualElement>("MinimapView", (string[])null).First();
							if (view == null)
							{
								view = rootVisualElement.Query<VisualElement>("Minimap", (string[])null).First();
							}
							VisualElement minimap = null;
							if (view != null)
							{
								minimap = view.Query<VisualElement>("Minimap", (string[])null).First();
								if (minimap == null)
								{
									minimap = view;
								}
							}
							if (minimap != null)
							{
								VisualElement fg = minimap.Query<VisualElement>("Foreground", (string[])null).First();
								VisualElement bg = minimap.Query<VisualElement>("Background", (string[])null).First();
								if (fg != null)
								{
									MinimapTextureSwapper.ApplyBackgroundImage(fg, foregroundTexture);
									flag = true;
								}
								if (bg != null)
								{
									MinimapTextureSwapper.ApplyBackgroundImage(bg, backgroundTexture);
									flag = true;
								}
								if (flag)
								{
									Debug.Log("[TinyBarnStubby] Swapped UIElements minimap foreground/background.");
								}
							}
						// Fallback: search all visual elements under root for matching names
						if (!flag)
						{
							try
							{
								var all = rootVisualElement.Query<VisualElement>().ToList();
								foreach (var el in all)
								{
									if (el == null) continue;
									string n = el.name ?? string.Empty;
									if (string.Equals(n, "Foreground", StringComparison.OrdinalIgnoreCase))
									{
										MinimapTextureSwapper.ApplyBackgroundImage(el, foregroundTexture);
										flag = true;
									}
									else if (string.Equals(n, "Background", StringComparison.OrdinalIgnoreCase))
									{
										MinimapTextureSwapper.ApplyBackgroundImage(el, backgroundTexture);
										flag = true;
									}
									if (flag)
									{
										Debug.Log("[TinyBarnStubby] Fallback applied minimap textures by scanning all VisualElements.");
										break;
									}
								}
							}
							catch (Exception ex)
							{
								Debug.LogWarning("[TinyBarnStubby] Minimap fallback scan failed: " + ex.Message);
							}
						}
					}
				}
			}
			result = flag;
			}
			return result;
		}

		// Token: 0x06000017 RID: 23 RVA: 0x00002AF8 File Offset: 0x00000CF8
		private VisualElement FindUIForegroundOrBackground()
		{
			foreach (UIMinimap minimapView in UnityObject.FindObjectsByType<UIMinimap>())
			{
				if (minimapView == null)
				{
					continue;
				}

				VisualElement foreground = GetMinimapVisualElement(MinimapForegroundField, minimapView);
				VisualElement background = GetMinimapVisualElement(MinimapBackgroundField, minimapView);
				if (foreground != null || background != null)
				{
					return foreground ?? background;
				}
			}

			UIDocument[] array = UnityObject.FindObjectsByType<UIDocument>();
			if (array == null || array.Length == 0)
			{
				return null;
			}
			foreach (UIDocument uidocument in array)
			{
				if (uidocument == null) continue;
				VisualElement rootVisualElement = uidocument.rootVisualElement;
				if (rootVisualElement == null) continue;
				// Check common container locations
				VisualElement minimapContainer = rootVisualElement.Q<VisualElement>("MinimapView") ?? rootVisualElement.Q<VisualElement>("Minimap");
				if (minimapContainer != null)
				{
					VisualElement fg = minimapContainer.Q<VisualElement>("Foreground");
					VisualElement bg = minimapContainer.Q<VisualElement>("Background");
					if (fg != null || bg != null)
					{
						return fg ?? bg;
					}
				}
				// Fallback: check root for direct Foreground/Background
				VisualElement directFg = rootVisualElement.Q<VisualElement>("Foreground");
				VisualElement directBg = rootVisualElement.Q<VisualElement>("Background");
				if (directFg != null || directBg != null)
				{
					return directFg ?? directBg;
				}
			}
			return null;
		}

		// Token: 0x06000018 RID: 24 RVA: 0x00002BA8 File Offset: 0x00000DA8
		private bool SwapLegacyGameObjects(Texture2D foregroundTexture, Texture2D backgroundTexture)
		{
			bool result = false;
			foreach (Transform transform in UnityObject.FindObjectsByType<Transform>())
			{
				bool flag = transform == null;
				if (!flag)
				{
					string a = transform.name ?? string.Empty;
					bool flag2 = string.Equals(a, "minimap_forground", StringComparison.OrdinalIgnoreCase) || string.Equals(a, "minimap_foreground", StringComparison.OrdinalIgnoreCase);
					if (flag2)
					{
						MinimapTextureSwapper.ApplyTextureToObject(transform.gameObject, foregroundTexture);
						result = true;
					}
					else
					{
						bool flag3 = string.Equals(a, "minimap_background", StringComparison.OrdinalIgnoreCase);
						if (flag3)
						{
							MinimapTextureSwapper.ApplyTextureToObject(transform.gameObject, backgroundTexture);
							result = true;
						}
					}
				}
			}
			return result;
		}

		// Token: 0x06000019 RID: 25 RVA: 0x00002C60 File Offset: 0x00000E60
		private static Texture2D LoadTextureFromModFolder(string modDir, params string[] possibleNames)
		{
			foreach (string text in possibleNames)
			{
				string text2 = Path.Combine(modDir, text);
				bool flag = !File.Exists(text2);
				if (flag)
				{
					text2 = Path.Combine(modDir, text + ".png");
				}
				bool flag2 = File.Exists(text2);
				if (flag2)
				{
					try
					{
						string fullPath = Path.GetFullPath(text2);
						if (LoadedTextureCache.TryGetValue(fullPath, out Texture2D cachedTexture) && cachedTexture != null)
						{
							return cachedTexture;
						}

						byte[] data = File.ReadAllBytes(text2);
						Texture2D texture2D = new Texture2D(2, 2, TextureFormat.RGBA32, false);
						bool flag3 = texture2D.LoadImage(data);
						if (flag3)
						{
							texture2D.name = Path.GetFileNameWithoutExtension(text2);
							LoadedTextureCache[fullPath] = texture2D;
							return texture2D;
						}
						UnityObject.Destroy(texture2D);
					}
					catch (Exception ex)
					{
						Debug.LogWarning("[TinyBarnStubby] Failed to load texture '" + text2 + "': " + ex.Message);
					}
				}
			}
			return null;
		}

		// Token: 0x0600001A RID: 26 RVA: 0x00002D3C File Offset: 0x00000F3C
		private static void ApplyBackgroundImage(VisualElement element, Texture2D texture)
		{
			bool flag = element == null || texture == null;
			if (!flag)
			{
				element.style.backgroundImage = new StyleBackground(texture);
				element.MarkDirtyRepaint();
			}
		}

		private void RestoreOriginalMinimap()
		{
			foreach (UIMinimap minimapView in UnityObject.FindObjectsByType<UIMinimap>())
			{
				if (minimapView == null)
				{
					continue;
				}

				ResetBackgroundImage(GetMinimapVisualElement(MinimapForegroundField, minimapView));
				ResetBackgroundImage(GetMinimapVisualElement(MinimapBackgroundField, minimapView));
			}

			foreach (UIDocument uidocument in UnityObject.FindObjectsByType<UIDocument>())
			{
				if (uidocument == null) continue;

				VisualElement root = uidocument.rootVisualElement;
				if (root == null) continue;

				ResetVisualElement(root, "Background");
				ResetVisualElement(root, "Foreground");
				ResetVisualElement(root, "Minimap");
			}
		}

		private static void ResetVisualElement(VisualElement root, string name)
		{
			if (root == null)
				return;

			VisualElement element = root.Q<VisualElement>(name);
			if (element == null)
				return;

			element.style.backgroundImage = StyleKeyword.Null;
			element.style.display = StyleKeyword.Null;
			element.MarkDirtyRepaint();
		}

		private static VisualElement GetMinimapVisualElement(FieldInfo field, UIMinimap minimapView)
		{
			return field != null && minimapView != null ? field.GetValue(minimapView) as VisualElement : null;
		}

		private static void ResetBackgroundImage(VisualElement element)
		{
			if (element == null)
			{
				return;
			}

			element.style.backgroundImage = StyleKeyword.Null;
			element.MarkDirtyRepaint();
		}

		// Token: 0x0600001B RID: 27 RVA: 0x00002D78 File Offset: 0x00000F78
		private static void ApplyTextureToObject(GameObject go, Texture2D tex)
		{
			bool flag = go == null || tex == null;
			if (!flag)
			{
				SpriteRenderer component = go.GetComponent<SpriteRenderer>();
				bool flag2 = component != null;
				if (flag2)
				{
					Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, (float)tex.width, (float)tex.height), new Vector2(0.5f, 0.5f), 100f);
					sprite.name = tex.name;
					component.sprite = sprite;
				}
				else
				{
					Renderer component2 = go.GetComponent<Renderer>();
					bool flag3 = component2 != null;
					if (flag3)
					{
						Material material = component2.sharedMaterial;
						bool flag4 = material == null;
						if (flag4)
						{
							material = new Material(Shader.Find("Sprites/Default"));
						}
						material.mainTexture = tex;
						component2.sharedMaterial = material;
					}
				}
			}
		}

		// Token: 0x0400000B RID: 11
		private const string SmallRinkRootName = "SmallRink";

		// Token: 0x0400000C RID: 12
		private const string ForegroundTextureName = "minimap_forground";

		// Token: 0x0400000D RID: 13
		private const string BackgroundTextureName = "minimap_background";

		// Token: 0x0400000E RID: 14
		private const string ForegroundAltTextureName = "minimap_foreground";

		// Token: 0x0400000F RID: 15
		private bool hasSwapped;

		private float nextCheckTime;

		private string appliedRinkName;

		private static readonly FieldInfo MinimapForegroundField = typeof(UIMinimap).GetField("foreground", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly FieldInfo MinimapBackgroundField = typeof(UIMinimap).GetField("background", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly Dictionary<string, Texture2D> LoadedTextureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
	}
}
