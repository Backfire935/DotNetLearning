using System.Threading.Tasks;

namespace MultiThreadingForms
{
    public partial class MultiThreadForm : Form
    {
        public MultiThreadForm()
        {
            InitializeComponent();
        }

        private async void button1_Click(object sender, EventArgs e)
        {
            int totalNum = 0;
            //await Loop().ConfigureAwait(false);
            for (int i = 0; i < 5; i++)
            {
                _ = Task.Run(() =>
                {
                    int taskId = i;
                    for (int j = 0; j < 100; j++)
                    {
                        totalNum++;
                        Console.Write($"taskId:{i}:{j}\n");
                        Thread.Sleep(100);
                    }
                    Console.Write($"taskId:{i} totalNum:{totalNum}\n");
                });
            }
            Console.Write($"totalNum:{totalNum}\n");
        }

        private async Task Loop()
        {
            /*for (int i = 0; i < 100; i++)
            {
                Thread.Sleep(100);
            }*/
            await Task.Run(() =>
            {
                for (int i = 0; i < 100; i++)
                {
                    Thread.Sleep(100);
                }
            });
        }

        private void Form1_Load(object sender, EventArgs e)
        {

        }

        //WaitAll
        private void button2_Click(object sender, EventArgs e)
        {
            try
            {
                var taskA = Task.Run(() =>
                {
                    throw new Exception("111");//编译器抓住直接继续
                    for (int i = 0; i < 100; i++)
                    {
                        Console.WriteLine($"TaskA:{i}");
                        Thread.Sleep(100);
                    }
                });
                var taskB = Task.Run(() =>
                {
                    for (int i = 0; i < 120; i++)
                    {
                        Console.WriteLine($"TaskB:{i}");
                        Thread.Sleep(100);
                    }
                });

                //Task.WaitAll(taskA, taskB);
                Console.WriteLine("All tasks completed.");
            }
            catch (AggregateException ex)
            {
                foreach (var innerEx in ex.Flatten().InnerExceptions)
                {
                    Console.WriteLine(innerEx);
                }
            }

        }

        //WhenAll
        private async void button3_Click(object sender, EventArgs e)
        {
            try
            {
                var taskA = Task.Run(() =>
                {
                    throw new Exception("222");//编译器抓住直接继续
                    for (int i = 0; i < 100; i++)
                    {
                        Console.WriteLine($"TaskA:{i}");
                        Thread.Sleep(100);
                    }
                });
                var taskB = Task.Run(() =>
                {
                    for (int i = 0; i < 120; i++)
                    {
                        Console.WriteLine($"TaskB:{i}");
                        Thread.Sleep(100);
                    }
                });
                await Task.WhenAll(taskA, taskB);
                Console.WriteLine("All tasks completed.");
            }
            catch (AggregateException ex)
            {
                foreach (var innerEx in ex.Flatten().InnerExceptions)
                {
                    Console.WriteLine(innerEx);
                }
            }
        }

        static object lockObj = new object();//锁对象
        //线程锁
        private void button4_Click(object sender, EventArgs e)
        {
            int index = 0;
            for (int i = 0; i < 120; i++)
            {
                var taskC = Task.Run(() =>//开启新任务
                {
                    lock (lockObj)//this指的是当前窗体对象
                    {//锁住当前代码块
                        Thread.Sleep(new Random().Next(1, 1000));
                        Console.WriteLine($"TaskB:{index}");
                        index++;
                    }
                });
                Thread.Sleep(1);
            }
        }

        //死锁案例
        static object alwaysLock1 = new object();//锁对象
        static object alwaysLock2 = new object();//锁对象

        private async void button5_Click(object sender, EventArgs e)
        {
            Task task1 = Task.Run(() => AlwaysLockMethod1());
            Task task2 = Task.Run(() => AlwaysLockMethod2());
            await Task.WhenAll(task1, task2);
        }

        private static void AlwaysLockMethod1()
        {
            lock (alwaysLock1)
            {
                Console.WriteLine("Locked alwaysLock1 in Method1");
                Thread.Sleep(100); // Simulate some work
                lock (alwaysLock2)
                {
                    Console.WriteLine("Locked alwaysLock2 in Method1");
                }
                Console.WriteLine("alwaysLock2 unlocked");
            }
            Console.WriteLine("alwaysLock1 unlocked");
        }

        private static void AlwaysLockMethod2()
        {
            lock (alwaysLock2)
            {
                Console.WriteLine("Locked alwaysLock2 in Method2");
                Thread.Sleep(100); // Simulate some work
                lock (alwaysLock1)
                {
                    Console.WriteLine("Locked alwaysLock1 in Method2");
                }
                Console.WriteLine("alwaysLock1 unlocked");
            }
            Console.WriteLine("alwaysLock2 unlocked");
        }

        CancellationTokenSource cts = new CancellationTokenSource();
        //任务继续操作
        private void button6_Click(object sender, EventArgs e)
        {
            var taskA = Task.Run(() =>
            {
                //throw new Exception("333");
                for (int i = 0; i < 100; i++)
                {
                    Console.WriteLine($"TaskA:{i}");
                    Thread.Sleep(10);
                    if (cts.Token.IsCancellationRequested)
                    {
                        Console.WriteLine("任务取消请求已发出");
                        cts.Token.ThrowIfCancellationRequested();
                    }
                }
            });

            var continueTaskA = taskA.ContinueWith(t =>
            {
                Console.WriteLine("任务已成功执行完成");
            }, TaskContinuationOptions.OnlyOnRanToCompletion);//仅在任务成功完成时执行

            var faultedTaskA = taskA.ContinueWith(t =>
            {
                Console.WriteLine("任务执行失败");
            }, TaskContinuationOptions.OnlyOnFaulted);//仅在任务失败时执行

            var canceledTaskA = taskA.ContinueWith(t =>
            {
                Console.WriteLine("任务被取消");
            }, TaskContinuationOptions.OnlyOnCanceled);//仅在任务被取消时执行

            cts.Cancel();//取消任务
            try
            {
                taskA.Wait();
            }
            catch (Exception)
            {
            }
        }

        private void button7_Click(object sender, EventArgs e)
        {
            var taskA = Task.Run(() =>
            {
                return new Post
                {
                    Id = 1,
                    Title = "Hello World",
                    Content = "This is a sample post."
                };
            });

            var taskInter = taskA.ContinueWith(t =>
            {
                var res = t.Result;
                Console.WriteLine(res.Content);
                return 1000;
            });

            var taskUserLevel = taskInter.ContinueWith(t =>
            {
                var res = t.Result;
                Console.WriteLine($"User level: {res}");
            });

        }

        private async void button8_Click(object sender, EventArgs e)
        {
            var post = await SendPost();
            Console.WriteLine(post.Content);
        }

        private async Task<Post> SendPost()
        {
            var res = await Task.Run(() =>
            {
                Thread.Sleep(10000);
                return new Post
                {
                    Id = 1,
                    Title = "Hello World",
                    Content = "This is a sample post111."
                };
            });
            return res;
            
        }
    }

    public class Post
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Content { get; set; }
    }
}
