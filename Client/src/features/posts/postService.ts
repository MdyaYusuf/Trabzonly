import { apiClient, apiClientResult } from '../../core/api/apiClient';
import type { ApiResponse, NoData, PagedResponse, CursorPagedResponse } from '../../core/types/ApiResponse';
import type {
  PostResponseDto,
  PostPreviewDto,
  CreatedPostResponseDto,
  CreatePostRequest,
  UpdatePostRequest,
  PostReactionResponseDto,
  PostListQuery,
  PostPlatformStatsDto,
} from './postTypes';

const API_URL = '/posts';

function isCreatePostPollRequest(value: unknown): value is NonNullable<CreatePostRequest['poll']> {
  if (typeof value !== 'object' || value == null) {
    return false;
  }

  const question = Reflect.get(value, 'question');
  const options = Reflect.get(value, 'options');

  if (typeof question !== 'string') {
    return false;
  }

  if (!Array.isArray(options)) {
    return false;
  }

  return options.every((option) => typeof option === 'string');
}

const objectToFormData = (obj: object): FormData => {
  const formData = new FormData();
  Object.entries(obj).forEach(([key, value]) => {
    if (value === undefined || value === null) {
      return;
    }

    if (value instanceof File) {
      formData.append(key, value);
      return;
    }

    if (key === 'poll' && isCreatePostPollRequest(value)) {
      const poll = value;
      formData.append('Poll.Question', poll.question);
      poll.options.forEach((option, index) => {
        formData.append(`Poll.Options[${index}]`, option);
      });
      return;
    }

    if (value instanceof Date) {
      formData.append(key, value.toISOString());
      return;
    }

    formData.append(key, String(value));
  });
  return formData;
};

const getAll = async (
  query: PostListQuery = {},
): Promise<ApiResponse<PagedResponse<PostResponseDto>>> => {
  const queryParams = new URLSearchParams();

  queryParams.set('pageNumber', String(query.pageNumber ?? 1));
  queryParams.set('pageSize', String(query.pageSize ?? 10));

  if (query.categoryId != null) {
    queryParams.set('categoryId', String(query.categoryId));
  }

  if (query.userId) {
    queryParams.set('userId', query.userId);
  }

  if (query.search?.trim()) {
    queryParams.set('search', query.search.trim());
  }

  if (query.sort) {
    queryParams.set('sort', query.sort);
  }

  return await apiClient<PagedResponse<PostResponseDto>>(`${API_URL}?${queryParams}`);
};

const getById = async (id: string): Promise<ApiResponse<PostResponseDto>> => {
  return await apiClientResult<PostResponseDto>(`${API_URL}/${id}`, {
    silentNotFound: true,
  });
};

const getTopCommented = async (count: number): Promise<ApiResponse<PostResponseDto[]>> => {
  return await apiClient<PostResponseDto[]>(`${API_URL}/top-commented/${count}`);
};

const getMostEngaged = async (count: number): Promise<ApiResponse<PostPreviewDto[]>> => {
  return await apiClient<PostPreviewDto[]>(`${API_URL}/most-engaged/${count}`);
};

const getPlatformStats = async (): Promise<ApiResponse<PostPlatformStatsDto>> => {
  return await apiClient<PostPlatformStatsDto>(`${API_URL}/stats/platform`);
};

const getRecent = async (
  count: number,
  lastDate?: string,
  lastId?: string
): Promise<ApiResponse<CursorPagedResponse<PostResponseDto>>> => {
  const queryParams = new URLSearchParams();

  if (lastDate) {
    queryParams.append('lastDate', lastDate);
  }
  if (lastId) {
    queryParams.append('lastId', lastId);
  }

  const qs = queryParams.toString() ? `?${queryParams.toString()}` : '';
  return await apiClient<CursorPagedResponse<PostResponseDto>>(`${API_URL}/recent/${count}${qs}`);
};

const add = async (request: CreatePostRequest): Promise<ApiResponse<CreatedPostResponseDto>> => {
  const formData = objectToFormData(request);
  return await apiClient<CreatedPostResponseDto>(API_URL, {
    method: 'POST',
    body: formData,
  });
};

const update = async (request: UpdatePostRequest): Promise<ApiResponse<NoData>> => {
  const formData = objectToFormData(request);
  return await apiClient<NoData>(API_URL, {
    method: 'PUT',
    body: formData,
  });
};

const remove = async (id: string): Promise<ApiResponse<NoData>> => {
  return await apiClient<NoData>(`${API_URL}/${id}`, {
    method: 'DELETE',
  });
};

const like = async (id: string): Promise<ApiResponse<PostReactionResponseDto>> => {
  return await apiClient<PostReactionResponseDto>(`${API_URL}/${id}/like`, {
    method: 'POST',
  });
};

const dislike = async (id: string): Promise<ApiResponse<PostReactionResponseDto>> => {
  return await apiClient<PostReactionResponseDto>(`${API_URL}/${id}/dislike`, {
    method: 'POST',
  });
};

const postService = {
  getAll,
  getById,
  getTopCommented,
  getMostEngaged,
  getPlatformStats,
  getRecent,
  add,
  update,
  remove,
  like,
  dislike,
};

export default postService;
