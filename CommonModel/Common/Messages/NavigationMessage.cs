using CommonModel.Common.Enums;

namespace CommonModel.Common.Messages
{
    public sealed class NavigationMessage<T>
    {
        public PageTag pageTage { get;}
        public T ? message {  get;}
        public NavigationMessage(PageTag tag) => pageTage = tag;
        public NavigationMessage(PageTag tag,T msg)
        {
            pageTage = tag;
            message = msg;
        }


    }
}
