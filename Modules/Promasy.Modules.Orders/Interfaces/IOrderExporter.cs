namespace Promasy.Modules.Orders.Interfaces;

internal interface IOrderExporter
{
    /// <summary>
    /// Creates the file of the order group and marks the group as generated. Does nothing for a missing or generated group.
    /// </summary>
    /// <exception cref="Promasy.Core.Exceptions.ServiceException">The group has no director or deputy, or its creator is not found.</exception>
    Task ExportToPdfFileAsync(string fileKey);
}