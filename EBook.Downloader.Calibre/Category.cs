// <copyright file="Category.cs" company="RossKing">
// Copyright (c) RossKing. All rights reserved.
// </copyright>

namespace EBook.Downloader.Calibre;

/// <summary>
/// Represents a category.
/// </summary>
/// <param name="CategoryType">The category type.</param>
/// <param name="TagName">The tag name.</param>
/// <param name="Count">The count.</param>
/// <param name="Rating">The rating.</param>
public record class Category(CategoryType CategoryType, string TagName, int Count, float Rating);