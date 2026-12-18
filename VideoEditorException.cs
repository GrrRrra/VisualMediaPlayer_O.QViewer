using System;

namespace VisualVideoEditor_Project.Exceptions
{
    public class VideoEditorException : Exception
    {
        public VideoEditorException() : base() { }

        public VideoEditorException(string message) : base(message) { }

        public VideoEditorException(string message, Exception innerException) : base(message, innerException) { }
    }
}
