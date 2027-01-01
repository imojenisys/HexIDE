using System.Collections.Generic;
using HexIDE.IDE;
using HexIDE.Runtime.ProjectElements;

namespace HexIDE.Events;

internal sealed record RelatedDocumentFilesChangedEvent(IReadOnlyList<RelatedDocumentDefinition> Documents) : IEvent;
